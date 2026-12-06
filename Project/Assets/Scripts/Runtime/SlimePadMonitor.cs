using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SlimeVania
{
    /// <summary>コントローラーから信号が届いているかを、画面左上と Shots/padlog.txt に出す。F1で表示の出し入れ。</summary>
    public sealed class SlimePadMonitor : MonoBehaviour
    {
        readonly Dictionary<int, double> last = new Dictionary<int, double>();
        readonly Dictionary<int, int> updates = new Dictionary<int, int>();
        bool show = Application.isEditor;
        string line = "", written = "";
        float nextWrite;
        GUIStyle style;

        void Start()
        {
#if UNITY_EDITOR
            var log = new System.Text.StringBuilder($"--- play {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
            foreach (var d in InputSystem.devices.OfType<Gamepad>())
                log.AppendLine($"DEVICE {d.displayName} name={d.name} id={d.deviceId} native={d.native} enabled={d.enabled} desc={d.description.capabilities}");
            Write(log.ToString());
#endif
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) show = !show;
            var parts = new List<string>();
            var state = new List<string>();
            foreach (var g in SlimeInput.UsablePads())
            {
                if (!last.TryGetValue(g.deviceId, out var before)) { before = g.lastUpdateTime; updates[g.deviceId] = 0; }
                else if (g.lastUpdateTime > before) updates[g.deviceId]++;
                last[g.deviceId] = g.lastUpdateTime;
                var held = string.Join(" ", g.allControls.OfType<UnityEngine.InputSystem.Controls.ButtonControl>()
                    .Where(b => !b.synthetic && !b.name.Contains("Stick") && b.isPressed).Select(b => b.name));
                var s = g.dpad.ReadValue();
                if (s.sqrMagnitude > .1f) held += " 十字" + s;
                parts.Add($"{g.displayName}: 受信{updates[g.deviceId]}回 押下[{held.Trim()}]");
                state.Add($"{g.displayName}#{g.deviceId} received={(updates[g.deviceId] > 0)} held=[{held.Trim()}]");
            }
            line = parts.Count == 0 ? "コントローラー: みつからない" : "コントローラー " + string.Join(" / ", parts);
#if UNITY_EDITOR
            var now = string.Join(" | ", state);
            if (Time.unscaledTime >= nextWrite && now != written)
            {
                nextWrite = Time.unscaledTime + .2f;
                written = now;
                Write($"{System.DateTime.Now:HH:mm:ss} focus={Application.isFocused} {now} :: {SlimeInput.Report}\n");
            }
#endif
        }

        static void Write(string text)
        {
            try { System.IO.File.AppendAllText(Application.dataPath + "/../../Shots/padlog.txt", text); }
            catch (System.Exception) { }
        }

        void OnGUI()
        {
            if (!show) return;
            if (style == null) style = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
            GUI.Label(new Rect(6, Screen.height - 26, Mathf.Min(Screen.width - 12, 620), 22), line + "  (F1で消す)", style);
        }
    }
}
