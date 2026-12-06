using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SlimeVania
{
    /// <summary>
    /// キーボードとパッドを1つの表にまとめる。描画フレームで押された事実を保持(ラッチ)し、
    /// 固定tickで取り出すため、短いタップも落とさない。タッチはPhase 5で同じ表に足す。
    /// </summary>
    public sealed class SlimeInput
    {
        static readonly Key[] LeftKeys = { Key.LeftArrow };
        static readonly Key[] RightKeys = { Key.RightArrow };
        static readonly Key[] UpKeys = { Key.UpArrow };
        static readonly Key[] DownKeys = { Key.DownArrow };
        static readonly Key[] JumpKeys = { Key.UpArrow, Key.Space, Key.Enter };
        static readonly Key[] FloatKeys = { Key.X };
        static readonly Key[] SplitKeys = { Key.C };
        static readonly Key[] AttackKeys = { Key.Z };
        const float DeadZone = .35f;

        SlimeButtons held;
        // かんたん魔法: 魔法ボタン1つで撃つ・長押しで必殺(ゲージ満タン)、切替ボタンで種類を回す。
        public static readonly string[] MagicNames = { "波動", "炎", "雷", "氷" };
        public int MagicSlot { get; private set; }
        /// <summary>魔法を切り替えた直後だけ、その名前を返す。</summary>
        public string MagicChanged { get; set; }
        /// <summary>必殺ゲージが満タンか(ゲーム側が毎フレーム入れる)。</summary>
        public bool GaugeFull;
        bool magicLatch, magicDown, switchLatch, holdFired, holdLatch;
        float magicSince;
        const float HoldSeconds = .3f;
        bool jumpLatch, jumpWasHeld, splitLatch, stickReady, attackLatch, pauseLatch, selectLatch, dashLatch, backLatch;
        bool waveLatch, elementLatch, specialLatch, specialDown, summonLatch;
        /// <summary>ふたりであそぶ中は、1Pは1台目のパッドに固定する。</summary>
        public bool TwoPlayer;
        P2Buttons secondHeld;
        float lastTapTime = -1;
        int lastTapDir;
        const float DoubleTap = .26f;
        readonly System.Collections.Generic.HashSet<Gamepad> readyPads = new System.Collections.Generic.HashSet<Gamepad>();
        /// <summary>画面上のコントローラー。無ければ null。</summary>
        public SlimeTouchPad Touch;

        // パッドの割り当て: 最初にボタンを押したパッドが1P、次に押した別のパッドが2P。
        // (Gamepad.all の並び順は接続の仕方で変わり、1台目が1Pとは限らないため)
        public Gamepad FirstPad, SecondPad;

        // 十字キー・スティックが一度でも中立に戻ったパッド。HORIPAD S等は最初の入力が届くまで左上いっぱいと読めるので、
        // それを「押した」と取って勝手に1P/2Pを決めたり、2Pが動きっぱなしになったりしないようにする。
        readonly System.Collections.Generic.HashSet<Gamepad> neutralPads = new System.Collections.Generic.HashSet<Gamepad>();

        bool Pressed(Gamepad g) =>
            g.buttonSouth.isPressed || g.buttonEast.isPressed || g.buttonWest.isPressed || g.buttonNorth.isPressed
            || g.startButton.isPressed || g.selectButton.isPressed || (neutralPads.Contains(g) && g.dpad.ReadValue().sqrMagnitude > .5f)
            || g.leftShoulder.isPressed || g.rightShoulder.isPressed;

        // OSから来た本物のパッドだけ使う。テストが残した仮想パッドが1Pを取ると、本物が一切効かなくなる。
        static bool Usable(Gamepad g) => g.added && (g.native || TestPad.IsMine(g));
        public static Gamepad[] UsablePads() => Gamepad.all.Where(Usable).ToArray();

        void ClaimPads()
        {
            var all = UsablePads();
            if (FirstPad != null && !Usable(FirstPad)) FirstPad = null;
            if (SecondPad != null && !Usable(SecondPad)) SecondPad = null;
            foreach (var g in all)
                if (g.dpad.ReadValue().sqrMagnitude < .01f && g.leftStick.ReadValue().magnitude < DeadZone) neutralPads.Add(g);
            for (int i = 0; i < all.Length; i++)
            {
                var g = all[i];
                if (g == FirstPad || g == SecondPad || !Pressed(g)) continue;
                if (FirstPad == null) FirstPad = g;
                else if (SecondPad == null && TwoPlayer) SecondPad = g;
            }
            // ふたりであそぶ中は、1Pが決まったら、もう1台のパッドが自動で2P。2P側がボタンを押すのを待たない。
            if (TwoPlayer && FirstPad != null && SecondPad == null)
                SecondPad = all.FirstOrDefault(g => g != FirstPad);
            // まだ誰も押していない間は、つながっているどれでも1Pとして動く
            if (FirstPad == null && all.Length > 0) anyPad = true; else anyPad = false;
        }
        bool anyPad;
        /// <summary>調査用の1行(Shots/pads.txt に書く)。</summary>
        public static string Report = "";

        /// <summary>描画フレームごとに呼ぶ。</summary>
        public void Poll()
        {
            var keyboard = Keyboard.current;
            ClaimPads();
            var pad = FirstPad;
            specialDown = false;
            magicDown = false;
            var next = new SlimeButtons();
            if (keyboard != null)
            {
                next.Left = Any(keyboard, LeftKeys);
                next.Right = Any(keyboard, RightKeys);
                next.Up = Any(keyboard, UpKeys);
                next.Down = Any(keyboard, DownKeys);
                next.Jump = Any(keyboard, JumpKeys);
                next.Float = Any(keyboard, FloatKeys);
                foreach (var key in JumpKeys) jumpLatch |= keyboard[key].wasPressedThisFrame;
                foreach (var key in AttackKeys) attackLatch |= keyboard[key].wasPressedThisFrame;
                pauseLatch |= keyboard[Key.Escape].wasPressedThisFrame || keyboard[Key.P].wasPressedThisFrame;
                selectLatch |= keyboard[Key.I].wasPressedThisFrame;
                foreach (var key in SplitKeys) splitLatch |= keyboard[key].wasPressedThisFrame;
                backLatch |= keyboard[Key.V].wasPressedThisFrame;
                waveLatch |= keyboard[Key.A].wasPressedThisFrame;
                summonLatch |= keyboard[Key.F].wasPressedThisFrame;
                elementLatch |= keyboard[Key.S].wasPressedThisFrame;
                specialLatch |= keyboard[Key.D].wasPressedThisFrame;
                specialDown |= keyboard[Key.D].isPressed;
                // 同じ向きを2回すばやく押すと体当たり。
                int tap = keyboard[Key.RightArrow].wasPressedThisFrame ? 1 : keyboard[Key.LeftArrow].wasPressedThisFrame ? -1 : 0;
                if (tap != 0)
                {
                    float now = Time.unscaledTime;
                    if (tap == lastTapDir && now - lastTapTime < DoubleTap) { dashLatch = true; lastTapTime = -1; }
                    else lastTapTime = now;
                    lastTapDir = tap;
                }
            }
            var pads = anyPad ? UsablePads() : pad != null ? new[] { pad } : new Gamepad[0];
            foreach (var each in pads)
            {
                pad = each;
                // 一部の互換パッド(HORIPAD S等)は、最初の入力が届くまで左上いっぱいと読める。
                // 中立を一度確認するまでスティックは使わない。
                var stick = pad.leftStick.ReadValue();
                if (stick.magnitude < DeadZone) readyPads.Add(pad);
                if (!readyPads.Contains(pad)) stick = Vector2.zero;
                next.Left |= pad.dpad.left.isPressed || stick.x < -DeadZone;
                next.Right |= pad.dpad.right.isPressed || stick.x > DeadZone;
                next.Up |= pad.dpad.up.isPressed || stick.y > DeadZone;
                next.Down |= pad.dpad.down.isPressed || stick.y < -DeadZone;
                // Nintendo配置: A=右(ジャンプ) / X=上(ふわり) / Y=左(ぶんれつ)
                splitLatch |= pad.buttonWest.wasPressedThisFrame;
                pauseLatch |= pad.startButton.wasPressedThisFrame;
                dashLatch |= pad.rightShoulder.wasPressedThisFrame;
                backLatch |= pad.leftShoulder.wasPressedThisFrame;
                attackLatch |= pad.buttonSouth.wasPressedThisFrame; // B=下: ぱくっ
                // 魔法: ZR=撃つ(満タンで長押し=必殺) / ZL=切り替え
                magicLatch |= pad.rightTrigger.wasPressedThisFrame;
                magicDown |= pad.rightTrigger.isPressed;
                switchLatch |= pad.leftTrigger.wasPressedThisFrame;
                summonLatch |= pad.rightStickButton.wasPressedThisFrame;
                specialLatch |= pad.leftStickButton.wasPressedThisFrame;
                specialDown |= pad.leftStickButton.isPressed;
                selectLatch |= pad.selectButton.wasPressedThisFrame; // −: まほう・わざをえらぶ画面
                ButtonControl jump = pad.buttonEast, spread = pad.buttonNorth;
                next.Jump |= jump.isPressed;
                next.Float |= spread.isPressed;
                jumpLatch |= jump.wasPressedThisFrame;
                // 十字キーの上でもジャンプ。
                next.Jump |= pad.dpad.up.isPressed;
                jumpLatch |= pad.dpad.up.wasPressedThisFrame;
            }
            // 画面パッドが壊れても、キーボードとコントローラーは止めない
            if (Touch != null)
            {
                try { Touch.Poll(); }
                catch (System.Exception e) { Debug.LogException(e); Touch = null; }
            }
            if (Touch != null)
            {
                next.Left |= Touch.Held(SlimeTouchPad.Button.Left);
                next.Right |= Touch.Held(SlimeTouchPad.Button.Right);
                next.Up |= Touch.Held(SlimeTouchPad.Button.Up);
                next.Down |= Touch.Held(SlimeTouchPad.Button.Down);
                next.Jump |= Touch.Held(SlimeTouchPad.Button.Jump) || Touch.Held(SlimeTouchPad.Button.Up);
                jumpLatch |= Touch.Hit(SlimeTouchPad.Button.Up);
                next.Float |= Touch.Held(SlimeTouchPad.Button.Float);
                jumpLatch |= Touch.Hit(SlimeTouchPad.Button.Jump);
                attackLatch |= Touch.Hit(SlimeTouchPad.Button.Attack);
                splitLatch |= Touch.Hit(SlimeTouchPad.Button.Split);
                pauseLatch |= Touch.Hit(SlimeTouchPad.Button.Pause);
                magicLatch |= Touch.Hit(SlimeTouchPad.Button.Magic);
                magicDown |= Touch.Held(SlimeTouchPad.Button.Magic);
                switchLatch |= Touch.Hit(SlimeTouchPad.Button.Switch);
                selectLatch |= Touch.Hit(SlimeTouchPad.Button.Select);
                // 十字キーを同じ向きにすばやく2回で体当たり(キーボードの→→と同じ)
                int touchTap = Touch.Hit(SlimeTouchPad.Button.Right) ? 1 : Touch.Hit(SlimeTouchPad.Button.Left) ? -1 : 0;
                if (touchTap != 0)
                {
                    float at = Time.unscaledTime;
                    if (touchTap == lastTapDir && at - lastTapTime < DoubleTap) { dashLatch = true; lastTapTime = -1; }
                    else lastTapTime = at;
                    lastTapDir = touchTap;
                }
            }
            if (switchLatch)
            {
                switchLatch = false;
                MagicSlot = (MagicSlot + 1) % MagicNames.Length;
                MagicChanged = MagicNames[MagicSlot];
            }
            if (Touch != null) Touch.SetMagic(MagicNames[MagicSlot], GaugeFull);
            if (magicLatch) { magicSince = Time.unscaledTime; holdFired = false; }
            // 満タンで押しつづけたら必殺。そのまま長押しすれば超必殺(Magic側の判定)。
            if (magicDown && !holdFired && GaugeFull && Time.unscaledTime - magicSince > HoldSeconds) holdFired = holdLatch = true;
            specialDown |= magicDown && holdFired;
            held = next;
            // 調査用: いまの割り当てと、読めた入力
            Report = $"1P={(FirstPad != null ? FirstPad.displayName : anyPad ? "(どれでも)" : "なし")} 2P={(SecondPad != null ? SecondPad.displayName : "なし")} two={TwoPlayer} "
                + $"L={next.Left} R={next.Right} U={next.Up} D={next.Down} Jump={next.Jump} atk={attackLatch} pause={pauseLatch}";
            PollSecond();
        }

        // 2P: 2台目のパッド。A=右(とぶ) / B=下(爆弾・パンチ) / X=上(技・キック) / Y=左(変形)
        void PollSecond()
        {
            if (!TwoPlayer || SecondPad == null) { secondHeld = default; return; }
            var pad = SecondPad;
            bool ready = neutralPads.Contains(pad); // 中立を一度確認するまで、十字キーとスティックは使わない
            var stick = ready ? pad.leftStick.ReadValue() : Vector2.zero;
            bool dLeft = ready && pad.dpad.left.isPressed, dRight = ready && pad.dpad.right.isPressed;
            bool dDown = ready && pad.dpad.down.isPressed, dUp = ready && pad.dpad.up.isPressed;
            secondHeld.Left = dLeft || stick.x < -DeadZone;
            secondHeld.Right = dRight || stick.x > DeadZone;
            secondHeld.Down = dDown || stick.y < -.5f;
            // 1Pと同じく、十字キーの上でもとぶ
            secondHeld.A = pad.buttonEast.isPressed || dUp;
            secondHeld.AHit |= pad.buttonEast.wasPressedThisFrame || (ready && pad.dpad.up.wasPressedThisFrame);
            secondHeld.BHit |= pad.buttonSouth.wasPressedThisFrame;
            secondHeld.XHit |= pad.buttonNorth.wasPressedThisFrame;
            secondHeld.YHit |= pad.buttonWest.wasPressedThisFrame;
        }

        /// <summary>固定tickごと。2台目が無ければ null(CPU)。</summary>
        public P2Buttons? ConsumeSecond()
        {
            if (!TwoPlayer || SecondPad == null) return null;
            var result = secondHeld;
            secondHeld.AHit = secondHeld.BHit = secondHeld.XHit = secondHeld.YHit = false;
            return result;
        }

        /// <summary>SELECT(−) / I で「まほう・わざ」をえらぶ画面を開く・閉じる。</summary>
        public bool ConsumeSelect()
        {
            var hit = selectLatch;
            selectLatch = false;
            return hit;
        }

        /// <summary>えらぶ画面から、必殺・召喚をすぐ出す(画面のボタンだけでも使えるように)。</summary>
        public void FireSpecial() { specialLatch = true; }
        public void FireSummon() { summonLatch = true; }

        /// <summary>えらぶ画面から、ZRで撃つ魔法を決める。</summary>
        public void SelectMagic(int slot)
        {
            MagicSlot = ((slot % MagicNames.Length) + MagicNames.Length) % MagicNames.Length;
        }

        public bool ConsumePause()
        {
            var hit = pauseLatch;
            pauseLatch = false;
            return hit;
        }

        /// <summary>固定tickごとに呼ぶ。</summary>
        public SlimeButtons Consume()
        {
            var result = held;
            result.JumpHit = jumpLatch || (held.Jump && !jumpWasHeld);
            result.SplitHit = splitLatch;
            splitLatch = false;
            result.AttackHit = attackLatch;
            result.DashHit = dashLatch;
            result.BackHit = backLatch;
            dashLatch = backLatch = false;
            result.WaveHit = waveLatch || (magicLatch && MagicSlot == 0);
            result.SummonHit = summonLatch;
            summonLatch = false;
            bool pickedHit = magicLatch && MagicSlot != 0;
            result.ElementHit = elementLatch || pickedHit;
            result.ElementPick = pickedHit ? MagicSlot : 0;
            result.SpecialHit = specialLatch || holdLatch;
            magicLatch = holdLatch = false;
            result.SpecialHeld = specialDown;
            waveLatch = elementLatch = specialLatch = false;
            attackLatch = false;
            jumpWasHeld = held.Jump;
            jumpLatch = false;
            return result;
        }

        /// <summary>中断・復帰で入力を残さない。</summary>
        public void Clear()
        {
            held = default;
            jumpLatch = false;
            splitLatch = false;
            attackLatch = false;
            pauseLatch = selectLatch = false;
            dashLatch = backLatch = false;
            waveLatch = elementLatch = specialLatch = summonLatch = false;
            magicLatch = magicDown = switchLatch = holdFired = holdLatch = false;
            secondHeld = default;
            jumpWasHeld = false;
        }

        static bool Any(Keyboard keyboard, Key[] keys)
        {
            foreach (var key in keys)
                if (keyboard[key].isPressed) return true;
            return false;
        }
    }

    /// <summary>自動テスト用の仮想パッド(エディタのテストメニューから使う)。</summary>
    public static class TestPad
    {
        static Gamepad pad, pad2;
        public static int Count => Gamepad.all.Count;
        public static bool IsMine(Gamepad g) => g != null && (g == pad || g == pad2);
        /// <summary>2台つないだ状態の試験用。2台目の仮想パッド。</summary>
        public static void AddSecond() { if (pad2 == null) pad2 = InputSystem.AddDevice<Gamepad>("TestPad2"); }
        public static Gamepad First => pad;
        public static Gamepad Second => pad2;
        public static void PressOn(Gamepad target, string what)
        {
            var state = new UnityEngine.InputSystem.LowLevel.GamepadState();
            var b = what switch
            {
                "south" => (UnityEngine.InputSystem.LowLevel.GamepadButton?)UnityEngine.InputSystem.LowLevel.GamepadButton.South,
                "east" => UnityEngine.InputSystem.LowLevel.GamepadButton.East,
                "right" => UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight,
                "left" => UnityEngine.InputSystem.LowLevel.GamepadButton.DpadLeft,
                "up" => UnityEngine.InputSystem.LowLevel.GamepadButton.DpadUp,
                _ => null,
            };
            if (b.HasValue) state = state.WithButton(b.Value);
            InputSystem.QueueStateEvent(target, state);
            InputSystem.Update();
        }
        /// <summary>前のテストが残した仮想パッドを消す(コンパイルをはさむと参照が切れて残る)。</summary>
        public static void Purge()
        {
            foreach (var g in Gamepad.all.ToArray())
                if (!g.native && g != pad && g.name.StartsWith("TestPad")) InputSystem.RemoveDevice(g);
        }
        public static void Add() { Purge(); if (pad == null) pad = InputSystem.AddDevice<Gamepad>("TestPad"); }
        /// <summary>ボタン状態を入れて、入力システムをその場で1回進める(同期テスト用)。</summary>
        public static void Frame(string what) { Press(what); InputSystem.Update(); }
        public static void Remove() { if (pad != null) InputSystem.RemoveDevice(pad); pad = null; if (pad2 != null) InputSystem.RemoveDevice(pad2); pad2 = null; }
        /// <summary>what: none / south / east / west / north / start / right / left / down / up</summary>
        public static void Press(string what)
        {
            if (pad == null) return;
            var state = new UnityEngine.InputSystem.LowLevel.GamepadState();
            UnityEngine.InputSystem.LowLevel.GamepadButton? b = what switch
            {
                "south" => UnityEngine.InputSystem.LowLevel.GamepadButton.South,
                "east" => UnityEngine.InputSystem.LowLevel.GamepadButton.East,
                "west" => UnityEngine.InputSystem.LowLevel.GamepadButton.West,
                "north" => UnityEngine.InputSystem.LowLevel.GamepadButton.North,
                "start" => UnityEngine.InputSystem.LowLevel.GamepadButton.Start,
                "select" => UnityEngine.InputSystem.LowLevel.GamepadButton.Select,
                "lshoulder" => UnityEngine.InputSystem.LowLevel.GamepadButton.LeftShoulder,
                "ltrigger" => UnityEngine.InputSystem.LowLevel.GamepadButton.LeftTrigger,
                "right" => UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight,
                "left" => UnityEngine.InputSystem.LowLevel.GamepadButton.DpadLeft,
                "down" => UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown,
                "up" => UnityEngine.InputSystem.LowLevel.GamepadButton.DpadUp,
                _ => null,
            };
            if (b.HasValue) state = state.WithButton(b.Value);
            InputSystem.QueueStateEvent(pad, state);
        }
    }
}
