using System;
using System.Collections;
using System.IO;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

// Only installed in the disposable test copy. Feed the same sequences that
// the Linux player emits after a fullscreen window move, before event merging.
[BepInPlugin("local.balloonpump.checkmouse", "Check Linux Unity Mouse Compatibility", "1.0.0")]
[BepInDependency("local.balloonpump.mousecompatibility")]
public sealed class CheckMouse : BaseUnityPlugin
{
    static Mouse testMouse;
    int clicks;

    static void AllowTestDevice(Mouse mouse, ref bool __result)
    {
        if (mouse == testMouse) __result = true;
    }

    static void Sample(Vector2 position, Vector2 delta = default, bool down = false)
    {
        var state = new MouseState { position = position, delta = delta };
        InputSystem.QueueStateEvent(testMouse, state.WithButton(MouseButton.Left, down));
    }

    static void Move(Vector2 at, Vector2 offset, bool down = false)
    {
        Vector2 delta = at - testMouse.position.ReadValue();
        Sample(at, delta, down);
        Sample(at + offset, delta, down);
    }

    static Vector2 Point(string name, float fraction = .5f)
    {
        var t = (RectTransform)GameObject.Find(name).transform;
        return t.TransformPoint(new Vector2(t.rect.xMin + fraction * t.rect.width, t.rect.center.y));
    }

    static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception(why + "; pointer " + testMouse.position.ReadValue());
    }

    IEnumerator Run()
    {
        Application.runInBackground = true;
        while (!GameObject.Find("OptionButton") || GameObject.Find("Loading screen")) yield return null;
        yield return null;
        testMouse = InputSystem.AddDevice<Mouse>();
        testMouse.MakeCurrent();
        var gear = GameObject.Find("OptionButton").GetComponent<Button>();
        gear.onClick.AddListener(() => clicks++);
        var p = Point(gear.name);
        var right = new Vector2(Screen.width, 0);
        var above = new Vector2(0, Screen.height);

        // A virtual device in windowed mode must pass through unchanged.
        Move(p, right);
        yield return null;
        Check(testMouse.position.ReadValue() == p + right, "Unexpected correction in windowed mode");

        // Substitute only the environment check. Use the installed input hook,
        // Unity's normal merging, and the real menu and slider for the rest.
        new Harmony("local.balloonpump.checkmouse").Patch(
            AccessTools.Method(typeof(LinuxUnityMouseCompatibility), "CanCorrect"),
            postfix: new HarmonyMethod(typeof(CheckMouse), nameof(AllowTestDevice)));

        int expectedClicks = 0;
        foreach (var offset in new[] { right, -2 * right, above, -above, Vector2.zero }) {
            var start = p + new Vector2(7, -3);
            Sample(start);
            yield return null;
            if (offset == Vector2.zero) Sample(p, p - start);
            else Move(p, offset);
            yield return null;
            Check(testMouse.position.ReadValue() == p && testMouse.delta.ReadValue() == p - start,
                  "Displaced hover or doubled motion " + offset);
            Sample(p + offset, down: true);
            yield return null;
            Check(testMouse.leftButton.isPressed && testMouse.position.ReadValue() == p, "Lost press");
            Sample(p + offset);
            yield return null;
            expectedClicks++;
            Check(GameObject.Find("OptionsOverlay") && clicks == expectedClicks &&
                  !testMouse.leftButton.isPressed, "Options click failed " + offset);
            var slider = GameObject.Find("CAMERASlider").GetComponent<Slider>();
            var low = Point(slider.name, .2f);
            var high = Point(slider.name, .8f);
            Sample(low);
            Sample(low + offset, down: true);
            yield return null;
            Check(slider.normalizedValue < .35f, "Slider did not receive press");
            if (offset == Vector2.zero) Sample(high, high - low, true);
            else Move(high, offset, true);
            yield return null;
            Check(slider.normalizedValue > .65f, "Drag failed " + offset);
            Sample(high + offset);
            yield return null;
            Check(testMouse.position.ReadValue() == high && !testMouse.leftButton.isPressed, "Lost release");
            // Releasing the slider can itself dismiss this game's overlay.
            if (GameObject.Find("OptionsOverlay")) {
                Sample(p);
                yield return null;
                Sample(p + offset, down: true);
                yield return null;
                Sample(p + offset);
                yield return null;
            }
            Check(!GameObject.Find("OptionsOverlay") && clicks == expectedClicks, "Overlay did not close cleanly");
        }

        // Immediately after entry, X11 can repeat an old point just outside
        // the window, then switch to the monitor offset during the press.
        var stale = new Vector2(Screen.width, -1);
        Sample(p);
        Sample(stale);
        yield return null;
        Check(testMouse.position.ReadValue() == p, "Stale position after pointer entry");
        Sample(stale, down: true);
        Sample(p - right, down: true);
        yield return null;
        Check(testMouse.position.ReadValue() == p && testMouse.leftButton.isPressed, "Stale press");
        Sample(p - right);
        yield return null;
        expectedClicks++;
        Check(GameObject.Find("OptionsOverlay") && clicks == expectedClicks, "Lost first click after moving");

        // The old point can also persist through both press and release.
        Sample(p);
        Sample(stale);
        yield return null;
        Sample(stale, down: true);
        yield return null;
        Sample(stale);
        yield return null;
        Check(!GameObject.Find("OptionsOverlay") && clicks == expectedClicks &&
              testMouse.position.ReadValue() == p && !testMouse.leftButton.isPressed, "Stale release");

        Sample(p);
        yield return null;
        var wheel = new MouseState { position = p + right, scroll = new Vector2(0, -1) };
        InputSystem.QueueStateEvent(testMouse, wheel);
        yield return null;
        Check(testMouse.position.ReadValue() == p && testMouse.scroll.ReadValue().y < 0, "Wheel input lost");

        // Several real motions can precede the single displaced copy in a frame.
        var origin = new Vector2(100, 100);
        var step = new Vector2(1, -1);
        Sample(origin);
        yield return null;
        for (int i = 1; i <= 6; i++) Sample(origin + i * step, step);
        Sample(origin + 6 * step + right, step);
        yield return null;
        Check(testMouse.position.ReadValue() == origin + 6 * step && testMouse.delta.ReadValue() == 6 * step,
              "Motion samples were lost or counted twice");

        // Leave a report explicitly addressed to a different Unity display intact.
        Sample(origin, step);
        InputSystem.QueueStateEvent(testMouse,
            new MouseState { position = origin + right, delta = step, displayIndex = 1 });
        yield return null;
        Check(testMouse.position.ReadValue() == origin + right && testMouse.displayIndex.ReadValue() == 1,
              "Input from another display was redirected");

        // Neither a genuine large motion nor a small out-of-bounds drag is a duplicate.
        Sample(p);
        yield return null;
        Sample(p + right, right);
        yield return null;
        Check(testMouse.position.ReadValue() == p + right, "Real motion was clamped");
        Sample(new Vector2(1, 100));
        Sample(new Vector2(-3, 100), new Vector2(-4, 0));
        yield return null;
        Check(testMouse.position.ReadValue().x == -3, "Pointer was trapped at the edge");
    }

    IEnumerator Start()
    {
        var run = Run();
        while (true) {
            try {
                if (!run.MoveNext()) break;
            } catch (Exception e) {
                File.WriteAllText("result.txt", "FAIL: " + e + "\n");
                Application.Quit(1);
                yield break;
            }
            yield return run.Current;
        }
        File.WriteAllText("result.txt", "PASS: " + clicks +
            " Options clicks, camera slider drags, releases, wheel, ordinary motion and windowed pass-through.\n");
        Application.Quit();
    }
}
