using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SlimeVania
{
    /// <summary>FPSの表示(Tabで消せる)。Unity上では実プレイの記録を Shots/perf.txt に残す。</summary>
    public sealed class SlimePerf : MonoBehaviour
    {
        Text label;
        Canvas canvas;
        float time, worst;
        int frames, slow;

        void Awake()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            label = new GameObject("fps", typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(transform, false);
            var area = label.rectTransform;
            area.anchorMin = area.anchorMax = area.pivot = new Vector2(1, 1);
            area.sizeDelta = new Vector2(300, 18);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 13;
            label.alignment = TextAnchor.UpperRight;
            label.color = new Color(1, 1, 1, .7f);
            label.raycastTarget = false;
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) canvas.enabled = !canvas.enabled;
            float delta = Time.unscaledDeltaTime;
            time += delta;
            frames++;
            worst = Mathf.Max(worst, delta);
            if (delta > .025f) slow++;
            if (time < 2) return;
            var line = $"FPS {frames / time:0}  最大 {worst * 1000:0}ms  遅いコマ {slow}";
            label.text = line;
#if UNITY_EDITOR
            System.IO.File.AppendAllText("../Shots/perf.txt",
                $"{System.DateTime.Now:HH:mm:ss} {line} focus={Application.isFocused}\n");
#endif
#if UNITY_EDITOR
            // つながっているパッドと、いま押されているか(コントローラーが効かない時の調査用)
            var sb = new System.Text.StringBuilder($"{System.DateTime.Now:HH:mm:ss} gamepads={Gamepad.all.Count} joysticks={Joystick.all.Count}\n");
            foreach (var g in Gamepad.all)
                sb.Append($"  {g.displayName} ({g.layout}) south={g.buttonSouth.isPressed} east={g.buttonEast.isPressed} dpad={g.dpad.ReadValue()} stick={g.leftStick.ReadValue()} start={g.startButton.isPressed}\n");
            foreach (var j in Joystick.all) sb.Append($"  JOY {j.displayName} ({j.layout})\n");
            sb.Append("  input: " + SlimeInput.Report + "\n");
            // つながっている全デバイスと、Unityが扱えなかったデバイス(2台目のパッド調査用)
            foreach (var d in UnityEngine.InputSystem.InputSystem.devices) sb.Append($"  DEV {d.displayName} ({d.layout}) iface={d.description.interfaceName} product={d.description.product}\n");
            var bad = new System.Collections.Generic.List<UnityEngine.InputSystem.Layouts.InputDeviceDescription>();
            UnityEngine.InputSystem.InputSystem.GetUnsupportedDevices(bad);
            foreach (var d in bad) sb.Append($"  UNSUPPORTED iface={d.interfaceName} product={d.product} maker={d.manufacturer} caps={(d.capabilities ?? "").Substring(0, System.Math.Min(160, (d.capabilities ?? "").Length))}\n");
            System.IO.File.WriteAllText("../Shots/pads.txt", sb.ToString());
#endif
            time = worst = 0;
            frames = slow = 0;
        }
    }
}
