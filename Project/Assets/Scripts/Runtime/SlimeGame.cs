using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SlimeVania
{
    /// <summary>固定60tickの進行、カメラ、スライムの表示と効果音。</summary>
    public sealed class SlimeGame : MonoBehaviour
    {
        const double TickSeconds = 1.0 / 60;

        [Serializable]
        class Cap { public int ty, x0, x1; }

        [Serializable]
        class Arena { public int x0, L, R, r0, r1, camY; public Cap cap; }

        [Serializable]
        class StageInfo { public Arena arena; public string boss; }

        [SerializeField] TextAsset stageMap, stageInfo;
        [SerializeField] Camera worldCamera;
        [SerializeField] Transform slime;
        [SerializeField] SpriteRenderer body;
        [SerializeField] Sprite idle, happy, wow, sleep, seep;
        [SerializeField] AudioSource speaker;
        [SerializeField] AudioClip jump, land, landSoft, seepSound, pop, floatSound, hurt, skid;
        [SerializeField] StageView view;
        [SerializeField] AudioClip[] worldClips; // WorldEventの順
        [SerializeField] AudioClip[] strikeClips; // Strikeの順
        SlimeFx fx;
        int lastPads;
        bool hadSecond;
        SlimeMagicFx magic;
        BossHazardView hazards;
        [SerializeField] AudioClip[] bgm; // title, dungeon, boss
        [SerializeField] AudioClip[] bossClips; // BossCueの順
        [SerializeField] AudioClip[] voices; // start, boss, win, dead
        SlimeScreens screens;
        SlimeSelect select;
        SlimeSound sound;
        [SerializeField] Sprite goddessArt, tearArt, tearSmall;
        SlimeOpening opening;
        SpriteRenderer fallingTear;
        // 女神像の目(ワールド座標)と、涙が床で弾けてスライムになるまでのtick
        const float StatueEyeX = 86.6f, StatueEyeY = 143.1f, Floor = 208;
        int birth;

        [SerializeField] Sprite[] titleBackgrounds;
        [SerializeField] Sprite goddessMid, slimeBlink, calmMoon, bloodMoon, bloodMoonSmall;
        SlimeScenes scenes;
        bool menuUp, menuDown, shopDown;
        int menuLR;
        int shopTurn;
        Vector2 shopAt = new Vector2(-9999, -9999);
        SpriteRenderer smith;
        int pauseTurn;

        public void BindTitle(Sprite[] backgrounds, Sprite goddess, Sprite blink, Sprite moon, Sprite blood, Sprite bloodSmall) =>
            (titleBackgrounds, goddessMid, slimeBlink, calmMoon, bloodMoon, bloodMoonSmall) = (backgrounds, goddess, blink, moon, blood, bloodSmall);

        /// <summary>タイトルで決定。はじめから は女神のオープニングへ、ボスせんテストはボスの部屋の前へ。</summary>
        void StartFromTitle()
        {
            sound.Effect("ok");
            int choice = scenes.MenuIndex;
            if (choice == 2)
            {
                world.TwoPlayer = input.TwoPlayer = !world.TwoPlayer;
                scenes.SetTwoPlayer(world.TwoPlayer);
                PlayerPrefs.SetInt("sv_two", world.TwoPlayer ? 1 : 0);
                return;
            }
            scenes.Show(SlimeScenes.Mode.None);
            screens.Show(SlimeScreens.Page.None);
            Music(1);
            if (choice == 0) { Progress.Reset(); motor.Heal(SlimeMotor.MaxHp); opening.Play(); return; }
            // ステージセレクト(テストプレイ用): 1面は女神の場面を飛ばして始め、2〜7面はその面を読みこむ
            int stage = scenes.SelectedStage;
            if (stage > 1) { UnityEngine.SceneManagement.SceneManager.LoadScene($"Stage{stage:00}"); return; }
            motor.Heal(SlimeMotor.MaxHp);
            StartBirth();
            return;
            motor.X = 189 * 16;
            motor.Y = 13 * 16 - motor.H;
            motor.Vx = motor.Vy = 0;
            motor.Dir = 1;
            motor.SetCheckpoint(motor.X, motor.Y);
            cameraX = Clamp(motor.X - PixelScreen.Width / 2.0, 0, MaxCameraX);
            cameraY = Clamp(motor.Y - PixelScreen.Height * .55, 0, MaxCameraY);
        }

        /// <summary>タイトルとエンディングの間。描画フレームごと。</summary>
        void UpdateScenes(bool pause)
        {
            var b = input.Consume();
            float delta = Dt;
            if (scenes.Current == SlimeScenes.Mode.Title)
            {
                if (b.Up && !menuUp) { scenes.MoveMenu(-1); sound.Effect("menu"); }
                if (b.Down && !menuDown) { scenes.MoveMenu(1); sound.Effect("menu"); }
                int lr = b.Right ? 1 : b.Left ? -1 : 0;
                if (lr != 0 && lr != menuLR && scenes.Opened && scenes.MenuIndex == 1) { scenes.TurnStage(lr); sound.Effect("menu"); }
                menuLR = lr;
                menuUp = b.Up;
                menuDown = b.Down;
                screens.Delay(delta);
                scenes.Tick(delta, false, false);
                bool decide = b.AttackHit || (b.JumpHit && !b.Up);
                if (!scenes.Opened) { if (screens.Ready && (decide || pause)) { scenes.Open(); sound.Effect("ok"); screens.Delay(0); } }
                else if (screens.Ready && decide) StartFromTitle();
            }
            else
            {
                scenes.Tick(delta, b.AttackHit || b.JumpHit, pause);
                if (scenes.Finished) UnityEngine.SceneManagement.SceneManager.LoadScene(0);
            }
            accumulator = 0;
            if (scenes.Current != SlimeScenes.Mode.None) lights?.Hide();
            if (scenes.Current != SlimeScenes.Mode.None)
                worldCamera.transform.position = scenes.CameraCenter + new Vector3(0, 0, -10);
            else Draw();
        }

        public void BindOpening(Sprite goddess, Sprite tear, Sprite small) => (goddessArt, tearArt, tearSmall) = (goddess, tear, small);
        Gamepad rumbling;
        AudioSource music;
        int deaths;

        public void BindStageOne(AudioClip[] tracks, AudioClip[] cues, AudioClip[] lines) =>
            (bgm, bossClips, voices) = (tracks, cues, lines);

        void Music(int index)
        {
            // 1=面の曲 2=ボス曲。面ごとの曲(Resources/BGM)があれば差しかえる。
            var clip = bgm[index];
            if (index > 0)
            {
                var own = Resources.Load<AudioClip>("BGM/" + (index == 1 ? "stage" : "boss") + StageNumber);
                if (own != null) clip = own;
            }
            if (music.clip == clip && music.isPlaying) return;
            music.clip = clip;
            music.Play();
        }

        void OnBoss(BossCue cue)
        {
            if (bossClips[(int)cue] != null) speaker.PlayOneShot(bossClips[(int)cue]);
            fx.OnBoss(cue, world.Boss);
            if (cue == BossCue.Start) music.Stop();
            if (cue == BossCue.Fight) { Music(2); sound.Voice("boss", 0, true); }
            if (cue == BossCue.Dead) { music.Stop(); sound.Voice("win", 0, true); }
            if (cue == BossCue.Cleared) screens.Show(SlimeScreens.Page.Clear);
        }

        void UpdateScreens(bool confirm)
        {
            switch (screens.Current)
            {
                case SlimeScreens.Page.Title:
                    if (!confirm) return;
                    screens.Show(SlimeScreens.Page.None);
                    opening.Play();
                    Music(1);
                    break;
                case SlimeScreens.Page.Dead:
                    if (!confirm) return;
                    screens.Show(SlimeScreens.Page.None);
                    Music(1);
                    break;
                case SlimeScreens.Page.Shop:
                    break;
                case SlimeScreens.Page.Clear:
                    if (!confirm) return;
                    screens.ClearTake();
                    PlayerPrefs.Save();
                    screens.Show(SlimeScreens.Page.None);
                    if (StageNumber < LastStage) { UnityEngine.SceneManagement.SceneManager.LoadScene($"Stage{StageNumber + 1:00}"); break; }
                    scenes.Show(SlimeScenes.Mode.Ending);
                    Music(0);
                    break;
                case SlimeScreens.Page.Pause:
                    break;
            }
        }

        readonly SlimeInput input = new SlimeInput();
        TileMap map;
        SlimeMotor motor;
        StageWorld world;
        double accumulator, cameraX, cameraY;
        int tick;
        bool crouch;

        public SlimeMotor Motor => motor;
        /// <summary>自動テスト用。0より大きいと、1回のUpdateで進む時間をこの値に固定する。</summary>
        public static double TestDelta;
        static float Dt => TestDelta > 0 ? (float)TestDelta : Time.unscaledDeltaTime;
        public int Tick => tick;
        public StageWorld World => world;

        public void BindStage(StageView stageView, AudioClip[] clips)
        {
            view = stageView;
            worldClips = clips;
        }

        public void BindStrikes(AudioClip[] clips) => strikeClips = clips;

        public void Bind(TextAsset map, TextAsset info, Camera camera, Transform slimeRoot, SpriteRenderer renderer,
            Sprite[] poses, AudioSource source, AudioClip[] clips)
        {
            stageMap = map;
            stageInfo = info;
            worldCamera = camera;
            slime = slimeRoot;
            body = renderer;
            (idle, happy, wow, sleep, seep) = (poses[0], poses[1], poses[2], poses[3], poses[4]);
            speaker = source;
            (jump, land, landSoft, seepSound, pop, floatSound, hurt, skid) =
                (clips[0], clips[1], clips[2], clips[3], clips[4], clips[5], clips[6], clips[7]);
        }

        int StageNumber => int.TryParse(stageMap.name.Replace("stage", ""), out int n) ? n : 1;
        const int LastStage = 7;
        static readonly string[] StageNames =
            { "忘却の地下牢", "蒼月の礼拝堂", "奇想の地獄", "天球の階梯", "薄明の国", "折り紙の黒き森", "時の止まった教会" };

        public static TileMap LoadMap(string mapText, string infoText)
        {
            var arena = JsonUtility.FromJson<StageInfo>(infoText).arena;
            var loaded = TileMap.Parse(mapText);
            // 縦に進む面(3・4面)は右の壁を持たない。
            if (arena.R > 0) loaded.PrepareArena(arena.L, arena.R, arena.r0, arena.r1);
            return loaded;
        }

        void Awake()
        {
            // コントローラーは、ウィンドウが手前でなくても読む(エディタで遊ぶときも効くように)
            UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            TestPad.Purge();
#if UNITY_EDITOR
            UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep; // スマホで遊んでいる間、画面を暗くしない
            Input.multiTouchEnabled = true;
            map = LoadMap(stageMap.text, stageInfo.text);
            if (StageNumber == 1) Footholds.Add(map);
            world = new StageWorld(map, stageMap.text);
            world.HideRelic(StageNumber);
            var info = JsonUtility.FromJson<StageInfo>(stageInfo.text);
            world.ConfigureArena(info.arena.x0, info.arena.L, info.arena.R, info.arena.r0, info.arena.r1, info.arena.camY, info.boss);
            if (info.arena.cap != null && info.arena.cap.ty > 0) world.ConfigureCap(info.arena.cap.ty, info.arena.cap.x0, info.arena.cap.x1);
            sound = GetComponent<SlimeSound>();
            var pad = new GameObject("TouchPad").AddComponent<SlimeTouchPad>();
            pad.Create();
            input.Touch = pad;
            new GameObject("Perf").AddComponent<SlimePerf>();
            new GameObject("PadMonitor").AddComponent<SlimePadMonitor>();
            new GameObject("KeyGuide").AddComponent<SlimeKeyGuide>();
            world.Happened += happened =>
            {
                speaker.PlayOneShot(worldClips[(int)happened]);
                sound.OnWorld(happened);
            };
            world.Moved += (kind, x, y, dir) =>
            {
                fx.OnMove(kind, x, y, dir);
                sound.OnMove(kind);
            };
            motor = world.Player;
            view.Create(world);
            hazards = new GameObject("Hazards").AddComponent<BossHazardView>();
            hazards.Create(world);
            magic = new GameObject("MagicFx").AddComponent<SlimeMagicFx>();
            magic.Create(world, new Material(Resources.Load<Shader>("SlimeAdditive")), name => sound.Effect(name), view);
            magic.Screen = fx;
            fx = new GameObject("Fx").AddComponent<SlimeFx>();
            fx.Create(world, stageInfo.text);
            screens = new GameObject("Screens").AddComponent<SlimeScreens>();
            screens.Create(world, stageInfo.text);
            screens.Stage = StageNumber;
            music = gameObject.AddComponent<AudioSource>();
            music.loop = true;
            music.volume = .55f;
            world.BossHappened += OnBoss;
            world.BossSay += text => screens.Banner(text);
            world.RelicFound += id =>
            {
                screens.Banner("隠された遺物「" + Progress.ItemNames[id] + "」を みつけた！ " + Progress.ItemEffects[id]);
                sound.Effect("ok");
            };
            world.TileBroken += (tx, ty) =>
            {
                view.BreakTile(tx, ty);
                fx.Crumble(tx * TileMap.Size + 8, ty * TileMap.Size + 8);
            };
            world.SecretFound += () =>
            {
                sound.Effect("crumble");
                sound.Effect("chest", .8f);
                screens.Banner("隠し部屋を見つけた！");
            };
            PlaceSmith();
            lights = gameObject.AddComponent<SlimeLights>();
            lights.Create(worldCamera, world, StageNumber, stageInfo.text);
            opening = new GameObject("Opening").AddComponent<SlimeOpening>();
            opening.Create(goddessArt, tearArt);
            scenes = new GameObject("Scenes").AddComponent<SlimeScenes>();
            scenes.Create(titleBackgrounds, goddessMid, idle, slimeBlink, happy, new Material(Resources.Load<Shader>("SlimeAdditive")), calmMoon, bloodMoon, bloodMoonSmall);
            scenes.Bell += () => sound.Effect("bell");
            scenes.Show(SlimeScenes.Mode.Title);
            // ふたりめは最初からいる。2台目のパッドが無ければCPUが自動で戦う。面が変わっても引きつぐ。
            world.TwoPlayer = input.TwoPlayer = PlayerPrefs.GetInt("sv_two", 1) == 1;
            scenes.SetTwoPlayer(world.TwoPlayer);
            select = new GameObject("Select").AddComponent<SlimeSelect>();
            select.Create(world, input);
            select.Sfx = name => sound.Effect(name);
            new GameObject("HtmlHud").AddComponent<HtmlHud>().Create(world, screens, scenes, opening, select, input);
            fallingTear = new GameObject("FallingTear", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            fallingTear.sprite = tearSmall;
            fallingTear.sortingOrder = 12;
            fallingTear.enabled = false;
            if (StageNumber == 1)
            {
                screens.Show(SlimeScreens.Page.Title);
                Music(0);
            }
            else
            {
                // 2面からは題字を飛ばして、そのまま始める。
                scenes.Show(SlimeScenes.Mode.None);
                screens.Show(SlimeScreens.Page.None);
                Music(1);
                screens.Banner($"STAGE {StageNumber:00}　{StageNames[StageNumber - 1]}");
            }
            world.Struck += (kind, x, y, amount, dir) =>
            {
                if (kind != Strike.Hurt) speaker.PlayOneShot(strikeClips[(int)kind]);
                if (kind == Strike.Absorb) sound.Voice("absorb", 0, true);
                if (kind == Strike.Kill) sound.Effect("hitBig", .8f);
            };
            cameraX = Clamp(motor.X - PixelScreen.Width / 2.0, 0, MaxCameraX);
            cameraY = Clamp(motor.Y - PixelScreen.Height * .55, 0, MaxCameraY);
            Draw();
        }

        double MaxCameraX => map.Columns * TileMap.Size - PixelScreen.Width;
        double MaxCameraY => map.Rows * TileMap.Size - PixelScreen.Height;

        void Update()
        {
            input.Poll();
            input.GaugeFull = world.Gauge >= StageWorld.GaugeMax;
            if (input.MagicChanged != null) { screens.Banner("まほう：" + input.MagicChanged); input.MagicChanged = null; }
            bool pause = input.ConsumePause();
            bool selectKey = input.ConsumeSelect();
            if (scenes.Current != SlimeScenes.Mode.None)
            {
                UpdateScenes(pause);
                return;
            }
            // SELECT(−): まほう・わざを えらぶ画面。開いている間は世界を止め、入力もここで使いきる。
            if (select.Open)
            {
                var pick = input.Consume();
                select.Tick(pick, pause, selectKey);
                if (!select.Open)
                {
                    input.Clear();
                    // えらぶ画面で A を押した必殺・召喚は、閉じたあとのこの瞬間に出す
                    var todo = select.TakeAction();
                    if (todo == "special") input.FireSpecial();
                    else if (todo == "summon") input.FireSummon();
                }
                accumulator = 0;
                Rumble(0);
                Draw();
                return;
            }
            if (selectKey && !opening.Playing && screens.Current == SlimeScreens.Page.None)
            {
                select.Show();
                sound.Effect("menu");
                input.Clear();
                accumulator = 0;
                Rumble(0);
                Draw();
                return;
            }
            if (pause && (screens.Current == SlimeScreens.Page.None || screens.Current == SlimeScreens.Page.Pause))
            {
                bool stop = screens.Current == SlimeScreens.Page.None;
                screens.Show(stop ? SlimeScreens.Page.Pause : SlimeScreens.Page.None);
                sound.Effect(stop ? "menu" : "cancel");
                if (stop) music.Pause(); else music.UnPause();
            }
            if (opening.Playing)
            {
                var skip = input.Consume();
                opening.Tick(Dt, skip.JumpHit || skip.AttackHit);
                if (!opening.Playing) StartBirth();
                Draw();
                return;
            }
            if (screens.Current != SlimeScreens.Page.None)
            {
                var buttons = input.Consume();
                // ポーズ中の ← → はページ切り替え(押した瞬間だけ)
                int turn = buttons.Right ? 1 : buttons.Left ? -1 : 0;
                // ごほうびは縦に並ぶので ↑↓ でも選べる
                if (screens.Current == SlimeScreens.Page.Clear && turn == 0) turn = buttons.Down ? 1 : buttons.Up ? -1 : 0;
                if (turn != 0 && turn != pauseTurn && screens.Current == SlimeScreens.Page.Pause) { screens.TurnPause(turn); sound.Effect("menu"); }
                if (turn != 0 && turn != pauseTurn && screens.Current == SlimeScreens.Page.Clear) { screens.ClearTurn(turn); sound.Effect("menu"); }
                pauseTurn = turn;
                if (screens.Current == SlimeScreens.Page.Shop)
                {
                    int move = buttons.Down ? 1 : buttons.Up ? -1 : 0;
                    if (move != 0 && move != shopTurn) { screens.ShopMove(move); sound.Effect("menu"); }
                    shopTurn = move;
                    screens.Delay(Dt);
                    if (screens.Ready && (buttons.AttackHit || buttons.BackHit || pause))
                    {
                        bool bought = false;
                        bool close = !buttons.AttackHit || screens.ShopPick(out bought);
                        if (close) { screens.Show(SlimeScreens.Page.None); sound.Effect("cancel"); }
                        else sound.Effect(bought ? "ok" : "cancel");
                    }
                    accumulator = 0;
                    Draw();
                    return;
                }
                screens.Delay(Dt);
                bool confirm = screens.Ready && (buttons.JumpHit || buttons.AttackHit);
                if (confirm && screens.Current != SlimeScreens.Page.Pause) sound.Effect("ok");
                UpdateScreens(confirm);
                Rumble(0);
                accumulator = 0;
                Draw();
                return;
            }
            // 画面の更新間隔は毎回わずかに揺れる。60Hz付近はちょうど1tickとみなし、
            // 「0回の次に2回」進むカクつきを防ぐ。
            double delta = Math.Min(Dt, .1f);
            if (Math.Abs(delta - TickSeconds) < .003) delta = TickSeconds;
            accumulator += delta;
            int steps = 0;
            while (accumulator >= TickSeconds - 1e-6 && steps < 4)
            {
                // ヒットストップ中は世界を止める。入力のラッチは次のtickまで残る。
                if (fx.Freeze())
                {
                    accumulator -= TickSeconds;
                    steps++;
                    continue;
                }
                if (birth > 0) { input.Consume(); BirthStep(); }
                else
                {
                    // 2台目のコントローラーをつないだら、2Pを人が動かせるようにする(外せばCPUに戻る)。
                    int pads = SlimeInput.UsablePads().Length;
                    if (pads >= 2 && lastPads < 2 && world != null)
                    {
                        world.TwoPlayer = input.TwoPlayer = true;
                        scenes.SetTwoPlayer(true);
                    }
                    lastPads = pads;
                    bool hasSecond = input.TwoPlayer && input.SecondPad != null;
                    if (hasSecond && !hadSecond) screens.Banner("2P：" + input.SecondPad.displayName + " で あそべるよ");
                    hadSecond = hasSecond;
                    world.P2Input = input.ConsumeSecond();
                    Step(input.Consume());
                }
                accumulator -= TickSeconds;
                steps++;
            }
            if (steps == 4) accumulator = 0;
            if (steps > 0) Draw();
            Rumble(fx.Trauma);
        }

        /// <summary>オープニングの続き。女神像の目から涙が落ち、床で弾けてスライムになる。</summary>
        void StartBirth()
        {
            birth = 1;
            motor.X = StatueEyeX - motor.W / 2;
            motor.Y = Floor - motor.H;
            motor.Vx = motor.Vy = 0;
            motor.Dir = 1;
            motor.SetCheckpoint(motor.X, motor.Y);
            cameraX = Clamp(motor.X - PixelScreen.Width / 2.0, 0, MaxCameraX);
            cameraY = Clamp(motor.Y - PixelScreen.Height * .55, 0, MaxCameraY);
        }

        void BirthStep()
        {
            birth++;
            fx.Tick(motor);
            // 30tickで床まで(重力 0.144)
            float t = birth - 1, y = StatueEyeY + .072f * t * t;
            if (y < Floor - 3)
            {
                fallingTear.enabled = birth > 8 || birth % 2 == 0;
                fallingTear.transform.position = new Vector3(StatueEyeX, -Mathf.Round(y), 0);
                return;
            }
            if (fallingTear.enabled)
            {
                fallingTear.enabled = false;
                fx.Birth(new Vector2(StatueEyeX, -Floor));
                sound.Effect("pop");
            }
            if (birth == 44) sound.Voice("start", 0, true);
            if (birth >= 70) birth = 0;
        }

        /// <summary>1tick進める。検証からも呼べる。</summary>
        public void Step(SlimeButtons buttons)
        {
            tick++;
            crouch = buttons.Down;
            int before = motor.Hp;
            world.Step(buttons);
            // 骸骨の武器屋: そばで ↓ を押すと店をひらく
            bool nearSmith = Math.Abs(motor.X + 6 - shopAt.x) < 22 && Math.Abs(motor.Y + motor.H - shopAt.y) < 20 && world.Boss == null;
            screens.Talk(nearSmith ? "↓ で 骸骨の武器屋と はなす" : null);
            if (nearSmith && buttons.Down && !shopDown && motor.OnGround) { screens.Show(SlimeScreens.Page.Shop); sound.Effect("menu"); }
            shopDown = buttons.Down;
            // 被弾は敵の処理(移動の後)で起きるので、HPの減りで音を鳴らす。
            Play(motor.Hp < before ? SlimeEvent.Hurt : motor.Event);
            if (motor.Hp < before) fx.Hurt(motor, before - motor.Hp);
            fx.Tick(motor);
            sound.OnMotor(motor.Event);
            if (motor.Hp < before) sound.Voice("hurt", .9f, true);
            sound.Tick(world);
            screens.Tick(motor);
            if (motor.Deaths != deaths)
            {
                deaths = motor.Deaths;
                world.ResetBoss();
                world.ResetMoves();
                music.Stop();
                sound.Voice("dead", 0, true);
                screens.Show(SlimeScreens.Page.Dead);
            }
            FollowCamera();
        }

        /// <summary>画面の揺れに合わせてコントローラーを振動させる。</summary>
        void Rumble(float trauma)
        {
            var pad = Gamepad.current;
            if (rumbling != null && rumbling != pad) rumbling.ResetHaptics();
            rumbling = pad;
            if (pad == null) return;
            float power = trauma > .3f ? trauma : 0;
            pad.SetMotorSpeeds(power * .7f, power * .5f);
        }

        void OnDisable() => rumbling?.ResetHaptics();

        SlimeLights lights;
        float bossZoom = 1, bossBars;
        string introCard;

        /// <summary>ボス登場: 黒帯 → ボスへ寄る → 名前の札 → 引いて戦闘開始。</summary>
        void BossCamera()
        {
            var b = world.Boss;
            bool intro = b != null && world.BossState == BossState.Intro;
            int t = b != null ? b.Time : 0;
            float target = intro && t < 115 ? 1.55f : 1;
            float frames = Dt * 60;
            bossZoom += (target - bossZoom) * Mathf.Min(1, .05f * frames);
            bossBars += ((intro ? 1 : 0) - bossBars) * Mathf.Min(1, .08f * frames);
            if (bossZoom < 1.005f) bossZoom = 1;
            if (bossBars < .01f) bossBars = 0;
            worldCamera.orthographicSize = PixelScreen.Height * .5f / bossZoom;
            if (bossZoom > 1 && b != null)
            {
                float k = Mathf.Clamp01((bossZoom - 1) / .55f);
                var center = worldCamera.transform.position;
                var aim = new Vector3(Round(b.X + b.W / 2), -Round(b.Y + b.H * .45), center.z);
                worldCamera.transform.position = Vector3.Lerp(center, aim, k);
            }
            screens.Letterbox(bossBars);
            if (intro && t >= 50 && introCard != world.BossName)
            {
                introCard = world.BossName;
                screens.Card(world.BossName, world.BossIndex == 6 ? "― 第一形態　赤月の司祭 ―" : "― 第" + "一二三四五六七"[Mathf.Clamp(StageNumber - 1, 0, 6)] + "の あるじ ―");
                fx.Hold(26);   // 一瞬 止まって、名前がドーン
                sound.Effect("ok");
            }
            if (b == null) introCard = null;
        }

        /// <summary>最初の祈りの像の左に、骸骨の武器屋を立たせる。</summary>
        void PlaceSmith()
        {
            if (world.Checkpoints.Count == 0) return;
            var c = world.Checkpoints[0];
            shopAt = new Vector2((float)c.X - 26, (float)c.Y);
            var data = Resources.Load<TextAsset>("BossParts/skeleton_smith");
            if (data == null) return;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            tex.LoadImage(data.bytes);
            smith = new GameObject("Smith", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            smith.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, 0), 4);   // 1ドット=4px の高精細絵
            smith.sortingOrder = 2;
            smith.transform.position = new Vector3(shopAt.x, -shopAt.y, 0);
        }

        void FollowCamera()
        {
            double targetX = motor.X + motor.W / 2 - PixelScreen.Width / 2.0 + motor.Dir * 26;
            double targetY = motor.Y - PixelScreen.Height * .56;
            double ease = .12;
            if (world.ArenaLocked) { targetX = world.ArenaCameraX; targetY = world.ArenaCameraY; ease = .08; }
            cameraX += (Clamp(targetX, 0, MaxCameraX) - cameraX) * ease;
            cameraY += (Clamp(targetY, 0, MaxCameraY) - cameraY) * .1;
        }

        int? bodyOrder;

        void Draw()
        {
            // HTMLは下がy+。Unityではyを反転し、整数ドットに丸める。
            float left = Round(cameraX), top = Round(cameraY);
            worldCamera.transform.position =
                new Vector3(left + PixelScreen.Width / 2f, -(top + PixelScreen.Height / 2f), -10);
            slime.position = new Vector3(Round(motor.X + motor.W / 2), -Round(motor.Y + motor.H), 0);
            // 乗っ取り中は敵の頭の上に乗る
            if (world.Host != null) slime.position += new Vector3(0, (float)world.Host.H - 3, 0);
            body.sortingOrder = world.Host != null ? 24 : bodyOrder ?? (bodyOrder = body.sortingOrder).Value;
            if (world.Host != null && bodyOrder == null) bodyOrder = 10;
            motor.BodyScale(tick, out double sx, out double sy);
            if (motor.Seeping) { sx = 1; sy = 1; }
            // しゃがみは見た目だけ(当たり判定と動きは変えない)。
            if (crouch && motor.OnGround && !motor.Seeping) { sx *= 1.18; sy *= .68; }
            float giant = (float)world.GiantScale;
            if (birth > 0)
            {
                // 涙が弾けてから、ぷるんと大きくなる
                float grow = Mathf.Clamp01((birth - 34) / 18f);
                float wobble = 1 + Mathf.Sin(Mathf.Max(0, birth - 34) * .5f) * .25f * (1 - grow);
                sx = grow * wobble; sy = grow / wobble;
            }
            slime.localScale = new Vector3((float)sx * giant, (float)sy * giant, 1);
            body.enabled = birth < 35 && birth > 0 ? false : !motor.InMachine && (world.Host != null || motor.Invincible % 8 < 4)
                && !(world.GiantTime > 0 && world.GiantTime < 180 && world.GiantTime % 10 < 4);
            view.Draw(left, top);
            BossCamera();
            var shake = fx.Shake();
            worldCamera.transform.position += (Vector3)shake;
            lights?.Tick(Time.time);
            fx.Draw(worldCamera.transform.position, slime.position, body.sprite, motor, slime.localScale);
            magic.Draw(worldCamera.transform.position);
            hazards.Refresh();
            body.flipX = motor.Dir < 0;
            body.sprite = motor.Seeping ? seep
                : motor.Floating ? happy
                : !motor.OnGround && motor.Vy > 3.4 ? wow
                : motor.Idle > 700 ? sleep
                : idle;
        }

        void Play(SlimeEvent happened)
        {
            var clip = happened switch
            {
                SlimeEvent.Jump => jump, SlimeEvent.Land => land, SlimeEvent.LandSoft => landSoft,
                SlimeEvent.Seep => seepSound, SlimeEvent.Pop => pop, SlimeEvent.Float => floatSound,
                SlimeEvent.Spikes => hurt, SlimeEvent.Hurt => hurt, SlimeEvent.Skid => skid, _ => null
            };
            // HTML版の効果音バス(0.8×全体0.9)は書き出し済みの音に含まれる。
            if (clip != null) speaker.PlayOneShot(clip);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) input.Clear();
            if (!focused) rumbling?.ResetHaptics();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) input.Clear();
        }

        static float Round(double v) => (float)Math.Floor(v + .5);
        static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;
    }
}
