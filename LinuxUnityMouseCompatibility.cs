using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[BepInPlugin(Id, "Linux Unity Mouse Compatibility", "1.0.0")]
public sealed class LinuxUnityMouseCompatibility : BaseUnityPlugin
{
    // Keep the original ID so existing settings and plugin dependencies still work.
    const string Id = "local.balloonpump.mousecompatibility";
    Harmony harmony;
    static ManualLogSource log;
    static bool reported;
    static Vector2? stalePosition;

    void Awake()
    {
        if (Application.platform != RuntimePlatform.LinuxPlayer) return;
        if (!Config.Bind("General", "Enabled", true,
            "Correct displaced mouse input in Fullscreen Window on Linux. Restart after changing.").Value)
            return;

        var build = GetType().Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        if (build != null) Logger.LogInfo("Build: " + build.InformationalVersion);

        // InputSystem.onEvent is too late: FastMouse has already combined the
        // local motion and the displaced copy, keeping only the second position.
        try {
            var manager = typeof(InputSystem).Assembly.GetType("UnityEngine.InputSystem.InputManager", true);
            var update = AccessTools.Method(manager, "OnUpdate",
                new[] { typeof(InputUpdateType), typeof(InputEventBuffer).MakeByRefType() });
            if (update == null) throw new MissingMethodException(manager.FullName, "OnUpdate");
            harmony = new Harmony(Id);
            harmony.Patch(update, prefix: new HarmonyMethod(typeof(LinuxUnityMouseCompatibility), nameof(BeforeUpdate)));
            log = Logger;
            Logger.LogInfo("Watching for displaced fullscreen mouse input.");
        } catch (Exception e) {
            Logger.LogWarning("Mouse workaround unavailable; keeping Unity input. " + e.Message);
        }
    }

    void OnDestroy()
    {
        log = null;
        stalePosition = null;
        harmony?.UnpatchSelf();
    }

    static bool CanCorrect(Mouse mouse)
    {
        if (mouse == null || !mouse.native || !Application.isFocused ||
            Screen.fullScreenMode != FullScreenMode.FullScreenWindow || Cursor.lockState == CursorLockMode.Locked)
            return false;

        // Balloon Pump Simulator has one window. Never combine input from
        // independently activated Unity displays.
        var displays = Display.displays;
        if (displays.Length < 2) return false;
        for (int i = 1; i < displays.Length; i++)
            if (displays[i].active) return false;
        return true;
    }

    static void BeforeUpdate(InputUpdateType updateType, ref InputEventBuffer eventBuffer)
    {
        if (log == null || eventBuffer.eventCount == 0 || updateType != InputUpdateType.Dynamic) return;
        try {
            var mouse = Mouse.current;
            if (!CanCorrect(mouse)) {
                stalePosition = null;
                return;
            }
            var bounds = new Rect(0, 0, Screen.width, Screen.height);
            // After a desktop monitor move, Display.main can still describe the
            // old monitor while Screen describes the newly resized window.
            var span = new Vector2(Math.Min(bounds.width, Display.main.systemWidth),
                                   Math.Min(bounds.height, Display.main.systemHeight));
            if (span.x <= 0 || span.y <= 0) return;

            mouse.CopyState(out MouseState previous);
            bool sameUpdate = false;
            var e = eventBuffer.bufferPtr;
            for (int i = 0; i < eventBuffer.eventCount; i++, e = e.Next()) {
                if (e.deviceId != mouse.deviceId || e.handled || !e.IsA<StateEvent>() ||
                    !mouse.displayIndex.ReadValueFromEvent(e, out int _)) continue;

                var state = StateEvent.GetState<MouseState>(e);
                if (Displaced(previous, state, sameUpdate, bounds, span)) {
                    state.position = previous.position;
                    mouse.position.WriteValueIntoEvent(state.position, e);
                    if (state.delta != Vector2.zero) {
                        state.delta = Vector2.zero;
                        mouse.delta.WriteValueIntoEvent(state.delta, e);
                    }
                    if (!reported) {
                        reported = true;
                        log.LogInfo("Corrected a fullscreen mouse position offset.");
                    }
                }
                previous = state;
                sameUpdate = true;
            }
        } catch (Exception e) {
            log.LogWarning("Mouse workaround disabled for this session: " + e.Message);
            log = null;
        }
    }

    static bool Displaced(MouseState previous, MouseState current, bool sameUpdate, Rect bounds, Vector2 span)
    {
        bool repeated = stalePosition == current.position;
        stalePosition = null;
        if (current.displayIndex != 0 || previous.displayIndex != 0 || !bounds.Contains(previous.position))
            return false;

        // On window entry X11 can send two stationary hover samples: the new
        // local point and the old off-screen point. A click before the first
        // motion can repeat that exact stale point on both press and release.
        if (current.delta == Vector2.zero && !bounds.Contains(current.position) &&
            (repeated || (sameUpdate && previous.delta == Vector2.zero &&
                          previous.buttons == 0 && current.buttons == 0 &&
                          previous.scroll == Vector2.zero && current.scroll == Vector2.zero))) {
            stalePosition = current.position;
            return true;
        }

        var jump = current.position - previous.position;
        if (Math.Abs(jump.x) < span.x && Math.Abs(jump.y) < span.y) return false;

        // UUM-150215: a motion is repeated with the same delta but a position
        // shifted by a monitor. A real fast movement has its own matching delta.
        if (current.delta != Vector2.zero)
            return sameUpdate && current.delta == previous.delta && current.delta != jump;

        // Button and wheel reports can carry the same offset even several
        // frames later. Keep the local position without replaying any actions.
        return current.buttons != previous.buttons || current.scroll != Vector2.zero ||
               (sameUpdate && !bounds.Contains(current.position));
    }
}
