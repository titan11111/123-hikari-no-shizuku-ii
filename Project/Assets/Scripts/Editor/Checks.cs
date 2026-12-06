using UnityEditor;
using UnityEngine;
using System.Linq;

namespace SlimeVania.EditorTools
{
    /// <summary>自動テストと確認用の移動。</summary>
    public static class Checks
    {
        static int next;

        [MenuItem("Titan/Run Checks")]
        public static void Run()
        {
            System.IO.Directory.CreateDirectory("../Shots");
            var log = new System.Text.StringBuilder();
            foreach (var test in new (string, System.Func<string>)[] { ("enemies", Enemies), ("tongue", Tongue), ("boss", BossFight), ("moves", Moves), ("motion", Motion), ("stage", Stage) })
            {
                try { log.AppendLine("== " + test.Item1).AppendLine(test.Item2()); }
                catch (System.Exception x) { log.AppendLine(x.ToString()); }
                System.IO.File.WriteAllText("../Shots/checks.txt", log.ToString());
            }
            System.IO.File.AppendAllText("../Shots/checks.txt", "DONE\n");
        }

        // Play中に敵ごとの場面を撮る。裏で動かしていても撮れるように、tickを直接進める。
        [MenuItem("Titan/Open Stage 2")]
        public static void OpenStage2() => UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Stage02.unity");

        [MenuItem("Titan/Open Stage 1")]
        public static void OpenStage1() => UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");

        // Play中に押すと、1〜7面を順に読み込んで開始地点を撮り、3面以降はゴール判定も確かめる。
        [MenuItem("Titan/Capture Stages")]
        public static void CaptureStages()
        {
            if (!EditorApplication.isPlaying) return;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var log = new System.Text.StringBuilder();
            int number = 1, wait = 0, last = -1;
            Application.runInBackground = true; // 裏に回っていてもコマを進める
            string NameOf(int n) => n == 1 ? "Main" : $"Stage{n:00}";
            System.IO.Directory.CreateDirectory("../Shots");
            UnityEngine.SceneManagement.SceneManager.LoadScene(NameOf(number));
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                if (Time.frameCount == last) return;
                last = Time.frameCount;
                if (++wait < 30) return;
                wait = 0;
                try
                {
                    var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
                    var type = typeof(SlimeVania.SlimeGame);
                    Object.FindFirstObjectByType<SlimeVania.SlimeScenes>().Show(SlimeVania.SlimeScenes.Mode.None);
                    Object.FindFirstObjectByType<SlimeVania.SlimeScreens>().Show(SlimeVania.SlimeScreens.Page.None);
                    type.GetField("birth", bf)?.SetValue(game, 0);
                    var draw = type.GetMethod("Draw", bf);
                    for (int t = 0; t < 60; t++) { game.Step(default); draw.Invoke(game, null); }
                    var camera = Camera.main;
                    camera.Render();
                    var target = camera.targetTexture;
                    RenderTexture.active = target;
                    var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                    image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                    image.Apply();
                    RenderTexture.active = null;
                    System.IO.File.WriteAllBytes($"../Shots/stage_{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}.png", image.EncodeToPNG());
                    Object.DestroyImmediate(image);
                    var p = game.Motor;
                    log.Append($"scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} stage{number} start=({p.X:0},{p.Y:0}) hp={p.Hp} enemies={game.World.Enemies.Count}");
                    if (number >= 3)
                    {
                        var a = UnityEngine.JsonUtility.FromJson<ArenaInfo>(
                            System.IO.File.ReadAllText($"Assets/Data/stage{number:00}.json")).arena;
                        var world = game.World;
                        if (number == 3) { p.X = 190; p.Y = 95 * 16; }
                        else if (number == 4) { p.X = 60; p.Y = 17 * 16 - p.H; }
                        else { p.X = (a.x0 + 9) * 16; p.Y = (a.r1 + 1) * 16 - p.H; }
                        p.Vx = p.Vy = 0;
                        var moves = new System.Collections.Generic.HashSet<string>();
                        int taken = 0, most = 0;
                        for (int t = 0; t < 4200; t++)
                        {
                            int before = p.Hp;
                            game.Step(default);
                            taken += System.Math.Max(0, before - p.Hp);
                            p.Heal(100);
                            if (world.Boss == null) continue;
                            moves.Add(world.BossMove);
                            most = System.Math.Max(most, world.BossAttacks.Count + world.Shots.Count);
                            // 段階の技も出すため、少しずつ体力を減らす。
                            if (t % 40 == 0 && world.Boss.Hp > world.Boss.MaxHp / 10) world.DamageBoss(world.Boss.MaxHp / 90, 1);
                            if (t % 600 == 450)
                            {
                                draw.Invoke(game, null);
                                camera.Render();
                                RenderTexture.active = target;
                                var shot = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                                shot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                                shot.Apply();
                                RenderTexture.active = null;
                                System.IO.File.WriteAllBytes($"../Shots/boss_{number}_{t / 600}.png", shot.EncodeToPNG());
                                Object.DestroyImmediate(shot);
                            }
                        }
                        log.AppendLine();
                        if (world.Boss == null) log.Append("  BOSS not started");
                        else
                        {
                            log.Append($"  boss={world.BossName} hp={world.Boss.Hp}/{world.Boss.MaxHp} form={world.BossForm} at=({world.Boss.X:0},{world.Boss.Y:0}) taken={taken} most={most} moves={string.Join(",", moves)}");
                            for (int t = 0; t < 3000 && !world.Cleared; t++) { p.Heal(100); world.DamageBoss(400, 1); game.Step(default); }
                            log.Append($" cleared={world.Cleared}");
                        }
                    }
                    log.AppendLine();
                    // 敵の種類ごとに自機を横へ置いて、240コマの状態と弾を記録して撮る。
                    var seen = new System.Collections.Generic.HashSet<SlimeVania.EnemyKind>();
                    foreach (var e in new System.Collections.Generic.List<SlimeVania.Enemy>(game.World.Enemies))
                    {
                        if (e.Kind == SlimeVania.EnemyKind.Dummy || !seen.Add(e.Kind)) continue;
                        var states = new System.Collections.Generic.HashSet<SlimeVania.EnemyState>();
                        int shots = 0;
                        p.X = e.X - 70; p.Y = e.Y + e.H - p.H; p.Vx = p.Vy = 0;
                        for (int t = 0; t < 240; t++)
                        {
                            p.Heal(100);
                            game.Step(default);
                            states.Add(e.State);
                            shots = System.Math.Max(shots, game.World.Shots.Count);
                            if (t == 150)
                            {
                                draw.Invoke(game, null);
                                camera.Render();
                                RenderTexture.active = target;
                                var shot = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                                shot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                                shot.Apply();
                                RenderTexture.active = null;
                                System.IO.File.WriteAllBytes($"../Shots/enemy_{number}_{e.Kind}.png", shot.EncodeToPNG());
                                Object.DestroyImmediate(shot);
                            }
                        }
                        log.AppendLine($"  {e.Kind} states={string.Join(",", states)} shots={shots} end=({e.X:0},{e.Y:0})");
                    }
                }
                catch (System.Exception e) { log.AppendLine($"stage{number} ERROR {e}"); }
                if (++number > 7)
                {
                    EditorApplication.update -= Tick;
                    System.IO.File.WriteAllText("../Shots/stages.txt", log + "DONE\n");
                    UnityEngine.SceneManagement.SceneManager.LoadScene("Main");
                    return;
                }
                UnityEngine.SceneManagement.SceneManager.LoadScene(NameOf(number));
            }
            EditorApplication.update += Tick;
        }

        // ボスの絵の確認用: 7面のボス部屋へ入り、攻撃を受けも与えもせず、粒の演出を消して撮る。
        [MenuItem("Titan/Capture Bosses Clean")]
        public static void CaptureBossesClean()
        {
            if (!EditorApplication.isPlaying) return;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var log = new System.Text.StringBuilder();
            int number = 1, wait = 0, last = -1;
            Application.runInBackground = true;
            string NameOf(int n) => n == 1 ? "Main" : $"Stage{n:00}";
            UnityEngine.SceneManagement.SceneManager.LoadScene(NameOf(1));
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                if (Time.frameCount == last) return;
                last = Time.frameCount;
                if (++wait < 30) return;
                wait = 0;
                try
                {
                    var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
                    var type = typeof(SlimeVania.SlimeGame);
                    Object.FindFirstObjectByType<SlimeVania.SlimeScenes>().Show(SlimeVania.SlimeScenes.Mode.None);
                    Object.FindFirstObjectByType<SlimeVania.SlimeScreens>().Show(SlimeVania.SlimeScreens.Page.None);
                    type.GetField("birth", bf)?.SetValue(game, 0);
                    var draw = type.GetMethod("Draw", bf);
                    var camera = Camera.main;
                    var p = game.Motor;
                    var world = game.World;
                    if (number == 1) { p.X = 189 * 16; p.Y = 12 * 16; }
                    else
                    {
                        var a = UnityEngine.JsonUtility.FromJson<ArenaInfo>(
                            System.IO.File.ReadAllText($"Assets/Data/stage{number:00}.json")).arena;
                        if (number == 3) { p.X = 190; p.Y = 95 * 16; }
                        else if (number == 4) { p.X = 60; p.Y = 17 * 16 - p.H; }
                        else { p.X = (a.x0 + 9) * 16; p.Y = (a.r1 + 1) * 16 - p.H; }
                    }
                    p.Vx = p.Vy = 0;
                    int shots = 0, alive = 0;
                    for (int t = 0; t < 1500 && shots < 4; t++)
                    {
                        game.Step(default);
                        p.Heal(100);
                        if (world.Boss == null || ++alive < 150 || alive % 97 != 0) continue;
                        foreach (var o in Object.FindObjectsByType<SlimeVania.SlimeFx>(FindObjectsInactive.Include, FindObjectsSortMode.None)) o.gameObject.SetActive(false);
                        foreach (var o in Object.FindObjectsByType<SlimeVania.SlimeMagicFx>(FindObjectsInactive.Include, FindObjectsSortMode.None)) o.gameObject.SetActive(false);
                        draw.Invoke(game, null);
                        camera.Render();
                        var target = camera.targetTexture;
                        RenderTexture.active = target;
                        var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                        image.Apply();
                        RenderTexture.active = null;
                        System.IO.File.WriteAllBytes($"../Shots/clean_{number}_{shots++}.png", image.EncodeToPNG());
                        Object.DestroyImmediate(image);
                        foreach (var o in Object.FindObjectsByType<SlimeVania.SlimeFx>(FindObjectsInactive.Include, FindObjectsSortMode.None)) o.gameObject.SetActive(true);
                        foreach (var o in Object.FindObjectsByType<SlimeVania.SlimeMagicFx>(FindObjectsInactive.Include, FindObjectsSortMode.None)) o.gameObject.SetActive(true);
                    }
                    log.AppendLine($"stage{number} boss={(world.Boss == null ? "none" : world.BossIndex.ToString())} shots={shots}");
                }
                catch (System.Exception e) { log.AppendLine($"stage{number} ERROR {e}"); }
                if (++number > 7)
                {
                    EditorApplication.update -= Tick;
                    System.IO.File.WriteAllText("../Shots/clean.txt", log + "DONE\n");
                    UnityEngine.SceneManagement.SceneManager.LoadScene("Main");
                    return;
                }
                UnityEngine.SceneManagement.SceneManager.LoadScene(NameOf(number));
            }
            EditorApplication.update += Tick;
        }

        // 武器・隠し遺物・ごほうび・店・HUD・ボスの振り向き(三面図の正面)をまとめて確かめる。
        // 武器はテスト中だけ全部Lv3にし、終わったら元の保存データに戻す。
        [MenuItem("Titan/Arms And Relic Test")]
        public static void ArmsAndRelicTest()
        {
            if (!EditorApplication.isPlaying) return;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public;
            var log = new System.Text.StringBuilder();
            string[] keys = { "sv_w0", "sv_w1", "sv_w2", "sv_w3", "sv_w4", "sv_items", "sv_silver" };
            var saved = new int[keys.Length];
            var had = new bool[keys.Length];
            for (int i = 0; i < keys.Length; i++) { had[i] = PlayerPrefs.HasKey(keys[i]); saved[i] = PlayerPrefs.GetInt(keys[i], 0); }
            for (int i = 0; i < 5; i++) PlayerPrefs.SetInt("sv_w" + i, 3);
            PlayerPrefs.SetInt("sv_items", 0);
            int number = 1, wait = 0, last = -1;
            Application.runInBackground = true;
            string NameOf(int n) => n == 1 ? "Main" : $"Stage{n:00}";
            // Progress の中の覚えている値を消して、上の設定を読みなおさせる
            void Reload()
            {
                var t = typeof(SlimeVania.Progress);
                var arms = (int[])t.GetField("arms", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
                for (int i = 0; i < arms.Length; i++) arms[i] = -1;
                t.GetField("items", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, -1);
                t.GetField("silver", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, -1);
            }
            Reload();
            UnityEngine.SceneManagement.SceneManager.LoadScene(NameOf(1));
            void Save(Camera camera, string file)
            {
                camera.Render();
                var target = camera.targetTexture;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes(file, image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                if (Time.frameCount == last) return;
                last = Time.frameCount;
                if (++wait < 30) return;
                wait = 0;
                try
                {
                    var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
                    var type = typeof(SlimeVania.SlimeGame);
                    Object.FindFirstObjectByType<SlimeVania.SlimeScenes>().Show(SlimeVania.SlimeScenes.Mode.None);
                    var screens = Object.FindFirstObjectByType<SlimeVania.SlimeScreens>();
                    screens.Show(SlimeVania.SlimeScreens.Page.None);
                    type.GetField("birth", bf)?.SetValue(game, 0);
                    var draw = type.GetMethod("Draw", bf);
                    var camera = Camera.main;
                    var p = game.Motor;
                    var world = game.World;
                    // 1) 隠し遺物(1〜6面)
                    SlimeVania.Item relic = null;
                    foreach (var item in world.Items) if (item.Relic >= 0) relic = item;
                    if (number <= 6)
                    {
                        if (relic == null) log.AppendLine($"NG stage{number} 遺物が置かれていない");
                        else
                        {
                            p.X = relic.X - 6; p.Y = relic.Y - 5; p.Vx = p.Vy = 0;
                            game.Step(default);
                            log.AppendLine($"{(SlimeVania.Progress.HasItem(relic.Relic) ? "OK" : "NG")} stage{number} 遺物「{SlimeVania.Progress.ItemNames[relic.Relic]}」 at ({relic.X:0},{relic.Y:0}) start=({world.Map.StartX:0},{world.Map.StartY:0})");
                        }
                    }
                    // 2) ボス部屋で武器を使う
                    if (number == 1) { p.X = 189 * 16; p.Y = 12 * 16; }
                    else
                    {
                        var a = UnityEngine.JsonUtility.FromJson<ArenaInfo>(System.IO.File.ReadAllText($"Assets/Data/stage{number:00}.json")).arena;
                        if (number == 3) { p.X = 190; p.Y = 95 * 16; }
                        else if (number == 4) { p.X = 60; p.Y = 17 * 16 - p.H; }
                        else { p.X = (a.x0 + 9) * 16; p.Y = (a.r1 + 1) * 16 - p.H; }
                    }
                    p.Vx = p.Vy = 0;
                    var hazards = Object.FindFirstObjectByType<SlimeVania.BossHazardView>();
                    var faceField = typeof(SlimeVania.BossHazardView).GetField("face", bf);
                    int armShots = 0, maxOrbs = 0, beams = 0, bursts = 0, fronts = 0, frames = 0;
                    int bossHp0 = -1, bossHp1 = -1;
                    for (int t = 0; t < 900; t++)
                    {
                        game.Step(default);
                        p.Heal(100);
                        foreach (var s in world.Shots) if (s.Arm > 0) armShots++;
                        maxOrbs = System.Math.Max(maxOrbs, world.Orbs.Count);
                        beams += world.Beams.Count > 0 ? 1 : 0;
                        bursts += world.Bursts.Count > 0 ? 1 : 0;
                        if (world.Boss != null && bossHp0 < 0 && world.BossHittable) bossHp0 = world.Boss.Hp;
                        if (world.Boss != null) bossHp1 = world.Boss.Hp;
                        draw.Invoke(game, null);
                        float face = faceField != null ? (float)faceField.GetValue(hazards) : 1;
                        if (world.Boss != null && System.Math.Abs(face) < .72f && fronts < 2 && number != 3)
                            Save(camera, $"../Shots/turn_{number}_{fronts++}.png");
                        if (t == 400 || (frames == 0 && world.Orbs.Count > 0 && world.Beams.Count > 0 && t > 200))
                            Save(camera, $"../Shots/arms_{number}_{frames++}.png");
                    }
                    log.AppendLine($"stage{number} 武器弾(延べ)={armShots} 鉄球={maxOrbs} 柱={beams}f 爆発={bursts}f ボスHP {bossHp0}->{bossHp1} 振り向き正面={fronts}");
                    // 3) ごほうび・店の文面(1面だけ)
                    if (number == 1)
                    {
                        var body = (UnityEngine.UI.Text)typeof(SlimeVania.SlimeScreens).GetField("body", bf).GetValue(screens);
                        screens.Show(SlimeVania.SlimeScreens.Page.Clear);
                        log.AppendLine("--- クリア画面 ---\n" + body.text);
                        screens.Show(SlimeVania.SlimeScreens.Page.Shop);
                        log.AppendLine("--- 武器屋 ---\n" + body.text);
                        screens.Show(SlimeVania.SlimeScreens.Page.None);
                        // HUD: 武器アイコンが画面内に並んでいるか
                        var hud = Object.FindFirstObjectByType<SlimeVania.HtmlHud>();
                        typeof(SlimeVania.HtmlHud).GetMethod("LateUpdate", bf).Invoke(hud, null);
                        var icons = (UnityEngine.UI.Image[])typeof(SlimeVania.HtmlHud).GetField("armIcons", bf).GetValue(hud);
                        var sb = new System.Text.StringBuilder("--- HUD 武器 ---\n");
                        foreach (var ic in icons) sb.Append($"{(ic.enabled ? "表示" : "なし")} x={ic.rectTransform.anchoredPosition.x:0} sprite={(ic.sprite != null)}\n");
                        log.Append(sb);
                    }
                }
                catch (System.Exception e) { log.AppendLine($"stage{number} ERROR {e}"); }
                if (++number > 7)
                {
                    EditorApplication.update -= Tick;
                    for (int i = 0; i < keys.Length; i++) { if (had[i]) PlayerPrefs.SetInt(keys[i], saved[i]); else PlayerPrefs.DeleteKey(keys[i]); }
                    PlayerPrefs.Save();
                    Reload();
                    System.IO.File.WriteAllText("../Shots/armstest.txt", log + "DONE\n");
                    UnityEngine.SceneManagement.SceneManager.LoadScene("Main");
                    return;
                }
                UnityEngine.SceneManagement.SceneManager.LoadScene(NameOf(number));
            }
            EditorApplication.update += Tick;
        }

        [MenuItem("Titan/Title Open Menu")]
        public static void TitleOpenMenu()
        {
            var scenes = Object.FindFirstObjectByType<SlimeVania.SlimeScenes>();
            if (EditorApplication.isPlaying && scenes != null) scenes.Open();
        }

        // 画面(UI込み)をそのまま撮る。タイトル → メニューを開いて撮る。
        [MenuItem("Titan/Capture Title Screens")]
        public static void CaptureTitleScreens()
        {
            if (!EditorApplication.isPlaying) return;
            Application.runInBackground = true;
            int frame = 0;
            void Tick()
            {
                frame++;
                var scenes = Object.FindFirstObjectByType<SlimeVania.SlimeScenes>();
                if (frame == 20) ScreenCapture.CaptureScreenshot("../Shots/ui_title.png");
                if (frame == 40 && scenes != null) scenes.Open();
                if (frame == 70) ScreenCapture.CaptureScreenshot("../Shots/ui_menu.png");
                if (frame > 80) EditorApplication.update -= Tick;
            }
            EditorApplication.update += Tick;
        }

        // バランス確認: 簡単な自動プレイヤー(近づいて舌の連打、波動、満タンで必殺)で各ボスと戦い、
        // 倒すまでの時間・受けたダメージ・やられた回数を記録する。2PはCPUで参加。
        [MenuItem("Titan/Balance Test")]
        public static void BalanceTest()
        {
            if (!EditorApplication.isPlaying) return;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var log = new System.Text.StringBuilder();
            int number = 1, wait = 0, last = -1;
            Application.runInBackground = true;
            string NameOf(int n) => n == 1 ? "Main" : $"Stage{n:00}";
            UnityEngine.SceneManagement.SceneManager.LoadScene(NameOf(1));
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                if (Time.frameCount == last) return;
                last = Time.frameCount;
                if (++wait < 30) return;
                wait = 0;
                try
                {
                    var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
                    Object.FindFirstObjectByType<SlimeVania.SlimeScenes>().Show(SlimeVania.SlimeScenes.Mode.None);
                    Object.FindFirstObjectByType<SlimeVania.SlimeScreens>().Show(SlimeVania.SlimeScreens.Page.None);
                    typeof(SlimeVania.SlimeGame).GetField("birth", bf)?.SetValue(game, 0);
                    var p = game.Motor;
                    var world = game.World;
                    world.TwoPlayer = false;
                    if (number == 1) { p.X = 189 * 16; p.Y = 12 * 16; }
                    else
                    {
                        var a = UnityEngine.JsonUtility.FromJson<ArenaInfo>(
                            System.IO.File.ReadAllText($"Assets/Data/stage{number:00}.json")).arena;
                        if (number == 3) { p.X = 190; p.Y = 95 * 16; }
                        else if (number == 4) { p.X = 60; p.Y = 17 * 16 - p.H; }
                        else { p.X = (a.x0 + 9) * 16; p.Y = (a.r1 + 1) * 16 - p.H; }
                    }
                    p.Vx = p.Vy = 0;
                    p.SetCheckpoint(p.X, p.Y);
                    int taken = 0, deaths0 = p.Deaths, t = 0, fightStart = -1;
                    for (; t < 15000 && !world.Cleared; t++)
                    {
                        int before = p.Hp;
                        var b = world.Boss;
                        var input = new SlimeVania.SlimeButtons();
                        if (b != null && world.BossHittable)
                        {
                            if (fightStart < 0) fightStart = t;
                            double dx = b.X + b.W / 2 - (p.X + 6), gap = System.Math.Abs(dx) - b.W / 2 - 6;
                            // 体の端から 14〜30 の間合いを保つ。近すぎれば下がる。
                            input.Right = dx > 0 ? gap > 30 : gap < 14;
                            input.Left = dx < 0 ? gap > 30 : gap < 14;
                            string mv = world.BossIndex >= 2 ? world.BossMove : world.BossState.ToString();
                            bool danger = mv.EndsWith("_T") || mv.EndsWith("Warn") || mv == "WARN";
                            input.AttackHit = t % 12 == 0 && gap < 40;
                            input.WaveHit = t % 90 == 45;
                            input.SpecialHit = world.Gauge >= SlimeVania.StageWorld.GaugeMax && t % 30 == 0;
                            bool high = b.Y + b.H < p.Y - 10;
                            input.Jump = (danger && t % 50 < 20) || (high && t % 40 < 22);
                            input.JumpHit = input.Jump && (t % 50 == 0 || t % 40 == 0);
                            input.Float = input.Jump;
                        }
                        game.Step(input);
                        if (p.Hp < before) taken += before - p.Hp;
                        else if (p.Deaths > deaths0 && p.Hp == SlimeVania.SlimeMotor.MaxHp && before < 100) taken += before;
                    }
                    log.AppendLine($"stage{number} boss={world.BossName} cleared={world.Cleared} fightSec={(t - System.Math.Max(0, fightStart)) / 60} taken={taken} deaths={p.Deaths - deaths0} bossHp={(world.Boss != null ? world.Boss.Hp : 0)}");
                }
                catch (System.Exception e) { log.AppendLine($"stage{number} ERROR {e.Message}"); }
                if (++number > 7)
                {
                    EditorApplication.update -= Tick;
                    System.IO.File.WriteAllText("../Shots/balance.txt", log + "DONE\n");
                    UnityEngine.SceneManagement.SceneManager.LoadScene("Main");
                    return;
                }
                UnityEngine.SceneManagement.SceneManager.LoadScene(NameOf(number));
            }
            EditorApplication.update += Tick;
        }

        // ボス登場(黒帯・寄り・名前の札)を実時間で撮り、そのあと教祖の4形態を撮る。7面で実行。
        [MenuItem("Titan/Capture Boss Intro")]
        public static void CaptureBossIntro()
        {
            if (!EditorApplication.isPlaying) return;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            Application.runInBackground = true;
            int frame = 0, shot = 0;
            UnityEngine.SceneManagement.SceneManager.LoadScene("Stage07");
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                frame++;
                var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
                if (game == null) return;
                var world = game.World;
                var p = game.Motor;
                if (frame == 30)
                {
                    Object.FindFirstObjectByType<SlimeVania.SlimeScenes>().Show(SlimeVania.SlimeScenes.Mode.None);
                    Object.FindFirstObjectByType<SlimeVania.SlimeScreens>().Show(SlimeVania.SlimeScreens.Page.None);
                    typeof(SlimeVania.SlimeGame).GetField("birth", bf)?.SetValue(game, 0);
                    var a = UnityEngine.JsonUtility.FromJson<ArenaInfo>(System.IO.File.ReadAllText("Assets/Data/stage07.json")).arena;
                    p.X = (a.x0 + 9) * 16; p.Y = (a.r1 + 1) * 16 - p.H; p.Vx = p.Vy = 0;
                }
                if (frame > 30 && p != null) p.Heal(100);
                var b = world?.Boss;
                if (b != null && world.BossState == SlimeVania.BossState.Intro && shot < 3 && b.Time >= new[] { 20, 70, 105 }[shot])
                    ScreenCapture.CaptureScreenshot($"../Shots/intro_{shot++}.png");
                if (shot == 3 && b != null && world.BossState != SlimeVania.BossState.Intro)
                {
                    shot = 4;
                    // 形態を進めて撮る
                    var draw = typeof(SlimeVania.SlimeGame).GetMethod("Draw", bf);
                    var camera = Camera.main;
                    for (int f = 1; f <= 4; f++)
                    {
                        if (f > 1) { b.Hp = (int)(b.MaxHp * new[] { 0, 0, .69, .39, .11 }[f]); }
                        for (int t = 0; t < 260; t++) { game.Step(default); p.Heal(100); }
                        draw.Invoke(game, null);
                        camera.Render();
                        var target = camera.targetTexture;
                        RenderTexture.active = target;
                        var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                        image.Apply();
                        RenderTexture.active = null;
                        System.IO.File.WriteAllBytes($"../Shots/cult_form{f}.png", image.EncodeToPNG());
                        Object.DestroyImmediate(image);
                    }
                    System.IO.File.WriteAllText("../Shots/intro.txt", "form=" + world.BossForm + " DONE");
                    EditorApplication.update -= Tick;
                }
                if (frame > 3000) { System.IO.File.WriteAllText("../Shots/intro.txt", "TIMEOUT boss=" + (b != null) + " state=" + world?.BossState); EditorApplication.update -= Tick; }
            }
            EditorApplication.update += Tick;
        }

        // 実際の画面(光の層・UI込み)を各面で撮る。スタート地点とボス部屋。
        [MenuItem("Titan/Capture Lit Stages")]
        public static void CaptureLitStages()
        {
            if (!EditorApplication.isPlaying) return;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            Application.runInBackground = true;
            int number = 1, frame = 0;
            string NameOf(int n) => n == 1 ? "Main" : $"Stage{n:00}";
            UnityEngine.SceneManagement.SceneManager.LoadScene(NameOf(1));
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                frame++;
                var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
                if (game == null) return;
                var p = game.Motor;
                if (frame == 25)
                {
                    Object.FindFirstObjectByType<SlimeVania.SlimeScenes>().Show(SlimeVania.SlimeScenes.Mode.None);
                    Object.FindFirstObjectByType<SlimeVania.SlimeScreens>().Show(SlimeVania.SlimeScreens.Page.None);
                    typeof(SlimeVania.SlimeGame).GetField("birth", bf)?.SetValue(game, 0);
                    typeof(SlimeVania.SlimeGame).GetField("opening", bf)?.GetValue(game);
                }
                if (frame == 70) ScreenCapture.CaptureScreenshot($"../Shots/lit_{number}_a.png");
                if (frame == 75)
                {
                    if (number == 1) { p.X = 186 * 16; p.Y = 12 * 16; }
                    else
                    {
                        var a = UnityEngine.JsonUtility.FromJson<ArenaInfo>(System.IO.File.ReadAllText($"Assets/Data/stage{number:00}.json")).arena;
                        if (number == 3) { p.X = 190; p.Y = 95 * 16; }
                        else if (number == 4) { p.X = 60; p.Y = 17 * 16 - p.H; }
                        else { p.X = (a.x0 + 6) * 16; p.Y = (a.r1 + 1) * 16 - p.H; }
                    }
                    p.Vx = p.Vy = 0;
                }
                if (frame > 75) p.Heal(100);
                if (frame == 330) ScreenCapture.CaptureScreenshot($"../Shots/lit_{number}_b.png");
                if (frame < 340) return;
                frame = 0;
                if (++number > 7)
                {
                    EditorApplication.update -= Tick;
                    System.IO.File.WriteAllText("../Shots/lit.txt", "DONE " + System.DateTime.Now);
                    return;
                }
                UnityEngine.SceneManagement.SceneManager.LoadScene(NameOf(number));
            }
            EditorApplication.update += Tick;
        }

        // 技の演出を実時間で撮る(1面のネズミの前)。波動・炎・雷・氷・必殺・超必殺。
        [MenuItem("Titan/Capture Magic Live")]
        public static void CaptureMagicLive()
        {
            if (!EditorApplication.isPlaying) return;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            Application.runInBackground = true;
            int frame = 0;
            var casts = new[] { "wave", "fire", "thunder", "ice", "special", "ultimate" };
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                frame++;
                var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
                if (game == null) return;
                var world = game.World;
                var p = game.Motor;
                if (frame == 5)
                {
                    Object.FindFirstObjectByType<SlimeVania.SlimeScenes>().Show(SlimeVania.SlimeScenes.Mode.None);
                    Object.FindFirstObjectByType<SlimeVania.SlimeScreens>().Show(SlimeVania.SlimeScreens.Page.None);
                    typeof(SlimeVania.SlimeGame).GetField("birth", bf)?.SetValue(game, 0);
                }
                int k = (frame - 20) / 90, t = (frame - 20) % 90;
                if (frame < 20) return;
                if (k >= casts.Length) { System.IO.File.WriteAllText("../Shots/magiclive.txt", "DONE"); EditorApplication.update -= Tick; return; }
                if (t == 0)
                {
                    var rat = world.Enemies.Find(e => e.Kind == SlimeVania.EnemyKind.Rat && !e.Dead && e.X > 300) ?? world.Enemies.Find(e => !e.Dead);
                    p.X = rat.X - 70; p.Y = rat.Y + rat.H - p.H; p.Vx = p.Vy = 0; p.Dir = 1; p.Heal(999);
                    typeof(SlimeVania.SlimeGame).GetField("cameraX", bf)?.SetValue(game, System.Math.Max(0, p.X - 150));
                    typeof(SlimeVania.SlimeGame).GetField("cameraY", bf)?.SetValue(game, System.Math.Max(0, p.Y - 120));
                    typeof(SlimeVania.StageWorld).GetProperty("Gauge").SetValue(world, 100);
                    foreach (var f in new[] { "waveWait", "elementWait", "specialWait" }) typeof(SlimeVania.StageWorld).GetField(f, bf)?.SetValue(world, 0);
                }
                if (t == 10)
                {
                    var b = new SlimeVania.SlimeButtons();
                    string c = casts[k];
                    if (c == "wave") b.WaveHit = true;
                    if (c == "fire") b.ElementHit = true;
                    if (c == "thunder") { b.ElementHit = true; b.Up = true; }
                    if (c == "ice") { b.ElementHit = true; b.Down = true; }
                    if (c == "special") { typeof(SlimeVania.StageWorld).GetProperty("Gauge").SetValue(world, 10); b.SpecialHit = true; }
                    if (c == "ultimate") { b.SpecialHit = true; b.SpecialHeld = true; }
                    game.Step(b);
                    if (c == "ultimate") for (int i = 0; i < 32; i++) game.Step(new SlimeVania.SlimeButtons { SpecialHeld = true });
                }
                if (t == (k == 5 ? 40 : 22)) ScreenCapture.CaptureScreenshot($"../Shots/live_{casts[k]}.png");
            }
            EditorApplication.update += Tick;
        }

        // ゲームビューの大きさを切り替える(スマホ縦の確認用)。
        static void GameViewSize(int w, int h, string label)
        {
            var asm = typeof(Editor).Assembly;
            var sizesType = asm.GetType("UnityEditor.GameViewSizes");
            var single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var instance = single.GetProperty("instance").GetValue(null);
            var group = sizesType.GetMethod("GetGroup").Invoke(instance, new object[] { (int)GameViewSizeGroupType.Standalone });
            var groupType = group.GetType();
            int total = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null), index = -1;
            var texts = (string[])groupType.GetMethod("GetDisplayTexts").Invoke(group, null);
            for (int i = 0; i < total; i++) if (texts[i].StartsWith(label)) index = i;
            if (index < 0)
            {
                var sizeType = asm.GetType("UnityEditor.GameViewSize");
                var kind = asm.GetType("UnityEditor.GameViewSizeType");
                var ctor = sizeType.GetConstructor(new[] { kind, typeof(int), typeof(int), typeof(string) });
                var size = ctor.Invoke(new object[] { System.Enum.Parse(kind, "FixedResolution"), w, h, label });
                groupType.GetMethod("AddCustomSize").Invoke(group, new[] { size });
                index = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null) - 1;
            }
            var gameView = EditorWindow.GetWindow(asm.GetType("UnityEditor.GameView"));
            gameView.GetType().GetMethod("SizeSelectionCallback", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(gameView, new object[] { index, null });
            // 全体が見えるように縮小表示
            try
            {
                var snap = gameView.GetType().GetMethod("SnapZoom", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var minScale = gameView.GetType().GetProperty("minScale", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                float fit = Mathf.Min((gameView.position.width - 10) / w, (gameView.position.height - 40) / h);
                snap?.Invoke(gameView, new object[] { fit });
            }
            catch (System.Exception e) { Debug.Log("zoom " + e.Message); }
        }

        [MenuItem("Titan/View iPhone Portrait")] public static void ViewPortrait() => GameViewSize(390, 844, "iPhone縦 390x844");
        [MenuItem("Titan/View iPhone Landscape")] public static void ViewLandscape() => GameViewSize(844, 390, "iPhone横 844x390");
        [MenuItem("Titan/View PC 768x432")] public static void ViewPc() => GameViewSize(768, 432, "SV 768x432");

        [MenuItem("Titan/Toggle Touch Pad")]
        public static void TogglePad() { SlimeVania.ScreenLayout.Forced = !SlimeVania.ScreenLayout.Forced; PlayerPrefs.SetInt("sv_pad", SlimeVania.ScreenLayout.Forced ? 1 : 0); }

        [MenuItem("Titan/Capture Screen")]
        public static void CaptureScreen() => ScreenCapture.CaptureScreenshot($"../Shots/screen_{System.DateTime.Now:HHmmss}.png");

        // パッドの自己テスト: 各ボタンの中心を押したことにして、そのボタンだけが反応するかを見る。
        // そのあとステージセレクトで3面を選び、3面が読みこまれるかを見る。
        [MenuItem("Titan/Pad And Stage Select Test")]
        public static void PadTest()
        {
            if (!EditorApplication.isPlaying) return;
            var pad = Object.FindFirstObjectByType<SlimeVania.SlimeTouchPad>();
            var log = new System.Text.StringBuilder($"mode={SlimeVania.ScreenLayout.Mode} game={SlimeVania.ScreenLayout.Game} screen={Screen.width}x{Screen.height}\n");
            var list = (SlimeVania.SlimeTouchPad.Button[])System.Enum.GetValues(typeof(SlimeVania.SlimeTouchPad.Button));
            int i = 0, frame = 0, ok = 0;
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                frame++;
                if (i < list.Length)
                {
                    foreach (var b in list)
                    {
                        pad.TestPoints.Add(pad.CenterOf(b));
                        pad.Poll();
                        var held = new System.Collections.Generic.List<string>();
                        foreach (var o in list) if (pad.Held(o)) held.Add(o.ToString());
                        bool good = held.Contains(b.ToString()) && (held.Count == 1 || b == SlimeVania.SlimeTouchPad.Button.Up);
                        if (good) ok++;
                        log.AppendLine($"  {b}: {(good ? "OK" : "NG")} held={string.Join(",", held)} at={pad.CenterOf(b)}");
                        pad.Poll();
                    }
                    i = list.Length;
                    return;
                }
                if (i == list.Length)
                {
                    i++;
                    log.AppendLine($"pad ok={ok}/{list.Length}");
                    var scenes = Object.FindFirstObjectByType<SlimeVania.SlimeScenes>();
                    scenes.Open();
                    scenes.TurnStage(1); scenes.TurnStage(1);
                    log.AppendLine("selected=" + scenes.SelectedStage);
                    var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
                    var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                    typeof(SlimeVania.SlimeScenes).GetProperty("MenuIndex").GetSetMethod(true).Invoke(scenes, new object[] { 1 });
                    typeof(SlimeVania.SlimeGame).GetMethod("StartFromTitle", bf).Invoke(game, null);
                    frame = 0;
                    return;
                }
                if (frame == 60)
                {
                    log.AppendLine("scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                    System.IO.File.WriteAllText("../Shots/padtest.txt", log.ToString());
                    EditorApplication.update -= Tick;
                }
            }
            EditorApplication.update += Tick;
        }

        // コントローラーの自動テスト: 仮想パッドを足し、本物と同じ入力の流れ(InputSystem → SlimeInput.Poll → SlimeGame.Update)を
        // その場で1フレームずつ回す(エディタが裏にいてもゲームが進まない問題を避ける)。
        [MenuItem("Titan/Controller Test")]
        public static void ControllerTest()
        {
            if (!EditorApplication.isPlaying) return;
            var log = new System.Text.StringBuilder();
            var bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
            var scenes = Object.FindFirstObjectByType<SlimeVania.SlimeScenes>();
            var update = typeof(SlimeVania.SlimeGame).GetMethod("Update", bf);
            int ok = 0, ng = 0;
            void Check(string what, bool pass, string detail) { if (pass) ok++; else ng++; log.AppendLine($"{(pass ? "OK" : "NG")} {what}: {detail}"); }
            bool Opened()
            {
                var t = typeof(SlimeVania.SlimeScenes);
                var p = t.GetProperty("Opened", bf);
                return p != null ? (bool)p.GetValue(scenes) : (bool)t.GetField("Opened", bf).GetValue(scenes);
            }
            void Run(string button, int frames) { for (int i = 0; i < frames; i++) { SlimeVania.TestPad.Frame(button); update.Invoke(game, null); } }
            try
            {
                SlimeVania.TestPad.Add();
                SlimeVania.SlimeGame.TestDelta = 1.0 / 60;
                log.AppendLine("pads=" + SlimeVania.TestPad.Count + " scene=" + scenes.Current);
                // タイトルの文字が出そろうまで待つ
                Run("none", 240);
                Run("south", 2); Run("none", 30);
                Check("Bでメニューが開く", Opened(), "opened=" + Opened());
                Run("down", 2); Run("none", 4);
                Check("十字下で2行目", scenes.MenuIndex == 1, "menu=" + scenes.MenuIndex);
                Run("right", 2); Run("none", 4);
                Check("十字右でステージ2", scenes.SelectedStage == 2, "stage=" + scenes.SelectedStage);
                Run("left", 2); Run("none", 4);
                Check("十字左でステージ1に戻る", scenes.SelectedStage == 1, "stage=" + scenes.SelectedStage);
                Run("up", 2); Run("none", 4);
                Check("十字上で1行目", scenes.MenuIndex == 0, "menu=" + scenes.MenuIndex);
                Run("south", 2); Run("none", 10);
                log.AppendLine("決定後 scene=" + scenes.Current);
                // タイトル画面と始まりの演出をBで送る
                for (int k = 0; k < 6; k++) { Run("south", 2); Run("none", 60); }
                // 始まりの演出をBで飛ばしながら、操作できるまで進める
                for (int k = 0; k < 40 && (scenes.Current != SlimeVania.SlimeScenes.Mode.None); k++) { Run("south", 2); Run("none", 20); }
                Run("none", 200);
                var m = game.Motor;
                double x0 = m.X, y0 = m.Y;
                Run("right", 60);
                Check("十字右で歩く", m.X > x0 + 15, $"X {x0:0} -> {m.X:0}");
                x0 = m.X;
                Run("left", 40);
                Check("十字左で戻る", m.X < x0 - 10, $"X {x0:0} -> {m.X:0}");
                Run("none", 30);
                y0 = m.Y;
                double top = y0;
                for (int i = 0; i < 20; i++) { Run("east", 1); top = System.Math.Min(top, m.Y); }
                Run("none", 40);
                Check("Aでジャンプ", top < y0 - 8, $"Y {y0:0} -> 最高 {top:0}");
                log.AppendLine("最後の入力: " + SlimeVania.SlimeInput.Report);
            }
            catch (System.Exception e) { ng++; log.AppendLine("例外: " + e); }
            finally { SlimeVania.TestPad.Remove(); SlimeVania.SlimeGame.TestDelta = 0; }
            log.Insert(0, $"コントローラーテスト OK {ok} / NG {ng}\n");
            System.IO.File.WriteAllText("../Shots/controllertest.txt", log.ToString());
        }

        [System.Serializable] class ArenaBox { public int x0, L, R, r0, r1; }
        [System.Serializable] class ArenaInfo { public ArenaBox arena; }

        [MenuItem("Titan/Capture Enemies")]
        public static void Capture()
        {
            var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
            if (!EditorApplication.isPlaying || game == null) return;
            var draw = typeof(SlimeVania.SlimeGame).GetMethod("Draw",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var camera = Camera.main;
            System.IO.Directory.CreateDirectory("../Shots");
            foreach (SlimeVania.EnemyKind kind in System.Enum.GetValues(typeof(SlimeVania.EnemyKind)))
            {
                var e = game.World.Enemies.Find(a => a.Kind == kind && !a.Dead);
                if (e == null) continue;
                var p = game.Motor;
                p.X = e.X - 70;
                p.Y = kind == SlimeVania.EnemyKind.Bat ? e.Y + 70 : e.Y + e.H - 11;
                p.Vx = p.Vy = 0;
                p.SetCheckpoint(p.X, p.Y);
                for (int t = 0; t < (kind == SlimeVania.EnemyKind.Bars ? 62 : 45); t++) game.Step(default);
                // 迫力の確認: 敵を踏みつけた直後の画面にする。
                p.Dir = 1;
                game.Step(new SlimeVania.SlimeButtons { AttackHit = true });
                for (int t = 0; t < 6; t++) game.Step(default);
                game.World.DamageEnemy(e, 10, 1, true);
                for (int t = 0; t < 3; t++) game.Step(default);
                draw.Invoke(game, null);
                camera.Render();
                var target = camera.targetTexture;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes("../Shots/enemy_" + kind + ".png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
                Debug.Log(kind + " hp=" + p.Hp);
            }
        }

        [MenuItem("Titan/Capture Boss")]
        public static void CaptureBoss()
        {
            var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
            if (!EditorApplication.isPlaying || game == null) return;
            var draw = typeof(SlimeVania.SlimeGame).GetMethod("Draw",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var camera = Camera.main;
            var p = game.Motor;
            p.X = 189 * 16; p.Y = 12 * 16; p.Vx = p.Vy = 0; p.Dir = 1;
            int shot = 0;
            for (int t = 0; t < 520 && shot < 4; t++)
            {
                game.Step(default);
                if (t != 170 && t != 270 && t != 330 && t != 480) continue;
                draw.Invoke(game, null);
                camera.Render();
                var target = camera.targetTexture;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes("../Shots/boss_" + shot++ + ".png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
        }

        [MenuItem("Titan/Capture Vampire")]
        public static void CaptureVampire()
        {
            var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
            if (!EditorApplication.isPlaying || game == null) return;
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var draw = typeof(SlimeVania.SlimeGame).GetMethod("Draw", hidden);
            var world = (SlimeVania.StageWorld)typeof(SlimeVania.SlimeGame).GetField("world", hidden).GetValue(game);
            foreach (var screen in Object.FindObjectsByType<SlimeVania.SlimeScreens>(FindObjectsSortMode.None))
                screen.Show(SlimeVania.SlimeScreens.Page.None);
            var camera = Camera.main;
            var p = game.Motor;
            p.X = 189 * 16; p.Y = 12 * 16; p.Vx = p.Vy = 0; p.Dir = 1;
            typeof(SlimeVania.StageWorld).GetMethod("StartVampire", hidden).Invoke(world, null);
            var seen = new System.Collections.Generic.HashSet<SlimeVania.BossState>();
            for (int t = 0; t < 4000 && seen.Count < 6; t++)
            {
                game.Step(default);
                p.Heal(100);
                var state = world.BossState;
                int at = state == SlimeVania.BossState.Pillar ? 40 : state == SlimeVania.BossState.Intro ? 140
                    : state == SlimeVania.BossState.Claw ? 21 : 20;
                if (world.Boss == null || world.Boss.Time != at || !seen.Add(state)) continue;
                draw.Invoke(game, null);
                camera.Render();
                var target = camera.targetTexture;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes("../Shots/vampire_" + (seen.Count - 1) + ".png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            Debug.Log("vampire shots " + string.Join(",", seen));
        }

        [MenuItem("Titan/Capture Moves")]
        public static void CaptureMoves()
        {
            var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
            if (!EditorApplication.isPlaying || game == null) return;
            var draw = typeof(SlimeVania.SlimeGame).GetMethod("Draw",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var camera = Camera.main;
            var p = game.Motor;
            var dummy = game.World.Enemies.Find(a => a.Kind == SlimeVania.EnemyKind.Knight && !a.Dead);
            int shot = 0;
            void Shot()
            {
                draw.Invoke(game, null);
                camera.Render();
                var target = camera.targetTexture;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                var bfx = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var bodyR = typeof(SlimeVania.SlimeGame).GetField("body", bfx)?.GetValue(game) as SpriteRenderer;
                System.IO.File.AppendAllText("../Shots/move_debug.txt", shot + " p=" + p.X + "," + p.Y + " cam=" + typeof(SlimeVania.SlimeGame).GetField("cameraX", bfx)?.GetValue(game)
                    + " body=" + (bodyR != null ? bodyR.enabled + " " + bodyR.transform.position + " a=" + bodyR.color.a + " active=" + bodyR.gameObject.activeInHierarchy : "null")
                    + " dummy=" + dummy.X + "," + dummy.Y + " dead=" + dummy.Dead + " camPos=" + camera.transform.position + "\n");
                System.IO.File.WriteAllBytes("../Shots/move_" + shot++ + ".png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            void Place(double dx)
            {
                p.X = dummy.X + dx; p.Y = dummy.Y + dummy.H - p.H; p.Vx = p.Vy = 0; p.Dir = 1;
                p.SetCheckpoint(p.X, p.Y);
                var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                typeof(SlimeVania.SlimeGame).GetField("cameraX", bf)?.SetValue(game, System.Math.Max(0, p.X - 150));
                typeof(SlimeVania.SlimeGame).GetField("cameraY", bf)?.SetValue(game, System.Math.Max(0, p.Y - 120));
                for (int t = 0; t < 20; t++) game.Step(default);
            }
            var scenesObj = Object.FindFirstObjectByType<SlimeVania.SlimeScenes>();
            scenesObj?.Show(SlimeVania.SlimeScenes.Mode.None);
            typeof(SlimeVania.SlimeGame).GetField("birth", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(game, 0);
            // 0-2: ぱく3段（三日月・交差斬り）
            Place(-34);
            for (int n = 0; n < 3; n++)
            {
                game.Step(new SlimeVania.SlimeButtons { AttackHit = true });
                for (int t = 0; t < 2; t++) game.Step(default);
                Shot();
                for (int t = 0; t < 5; t++) game.Step(default);
            }
            // 3: 体当たりの多重残像
            Place(-110);
            game.Step(new SlimeVania.SlimeButtons { DashHit = true, Right = true });
            for (int t = 0; t < 9; t++) game.Step(new SlimeVania.SlimeButtons { Right = true });
            Shot();
            // 4: 急降下 → 地面の衝撃波
            Place(-20);
            game.Step(new SlimeVania.SlimeButtons { Jump = true, JumpHit = true });
            for (int t = 0; t < 22; t++) game.Step(new SlimeVania.SlimeButtons { Jump = true });
            game.Step(new SlimeVania.SlimeButtons { Down = true, AttackHit = true });
            for (int t = 0; t < 60 && !p.OnGround; t++) game.Step(new SlimeVania.SlimeButtons { Down = true });
            for (int t = 0; t < 5; t++) game.Step(default);
            Shot();
        }

        [MenuItem("Titan/Capture Magic")]
        public static void CaptureMagic()
        {
            var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
            if (!EditorApplication.isPlaying || game == null) return;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var type = typeof(SlimeVania.SlimeGame);
            var draw = type.GetMethod("Draw", bf);
            var camera = Camera.main;
            var world = game.World;
            var p = game.Motor;
            var dummy = world.Enemies.Find(a => a.Kind == SlimeVania.EnemyKind.Rat && !a.Dead && a.X > 400);
            Object.FindFirstObjectByType<SlimeVania.SlimeScenes>()?.Show(SlimeVania.SlimeScenes.Mode.None);
            Object.FindFirstObjectByType<SlimeVania.SlimeScreens>()?.Show(SlimeVania.SlimeScreens.Page.None);
            type.GetField("birth", bf)?.SetValue(game, 0);
            var log = new System.Text.StringBuilder();
            void Shot(string name)
            {
                draw.Invoke(game, null);
                camera.Render();
                var target = camera.targetTexture;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes("../Shots/magic_" + name + ".png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
                log.AppendLine(name + " gauge=" + world.Gauge + " spells=" + world.Spells.Count + " 2P=" + world.SecondActive + " 2Php=" + world.SecondHp);
            }
            void Run(int ticks) { for (int t = 0; t < ticks; t++) game.Step(default); }
            void Place()
            {
                p.X = dummy.X - 60; p.Y = dummy.Y + dummy.H - p.H; p.Vx = p.Vy = 0; p.Dir = 1;
                p.SetCheckpoint(p.X, p.Y);
                type.GetField("cameraX", bf)?.SetValue(game, System.Math.Max(0, p.X - 150));
                type.GetField("cameraY", bf)?.SetValue(game, System.Math.Max(0, p.Y - 120));
                Run(180);
                p.Dir = 1;
                Object.FindFirstObjectByType<SlimeVania.SlimeMagicFx>()?.Clear();
            }
            // SlimeMagicFx は描画のたびに寿命が進むので、撮る直前にだけ Draw する
            Place(); game.Step(new SlimeVania.SlimeButtons { WaveHit = true }); Run(6); Shot("1wave");
            Place(); game.Step(new SlimeVania.SlimeButtons { ElementHit = true }); Run(8); Shot("2fire");
            Place(); game.Step(new SlimeVania.SlimeButtons { ElementHit = true, Up = true }); Shot("3thunder");
            Place(); game.Step(new SlimeVania.SlimeButtons { ElementHit = true, Down = true }); Shot("4ice");
            Place(); game.Step(new SlimeVania.SlimeButtons { SpecialHit = true }); Shot("5special");
            Place();
            typeof(SlimeVania.StageWorld).GetProperty("Gauge").SetValue(world, 100);
            game.Step(new SlimeVania.SlimeButtons { SpecialHit = true, SpecialHeld = true });
            for (int t = 0; t < 32; t++) game.Step(new SlimeVania.SlimeButtons { SpecialHeld = true });
            for (int t = 0; t < 12; t++) draw.Invoke(game, null);
            Shot("6ultimate");
            world.TwoPlayer = true;
            Place(); Shot("7two");
            world.P2Input = new SlimeVania.P2Buttons { YHit = true }; game.Step(default); world.P2Input = null; Shot("8human");
            world.TwoPlayer = false;
            game.Step(default);
            System.IO.File.WriteAllText("../Shots/magic.txt", log.ToString());
        }

        [MenuItem("Titan/Capture Footholds")]
        public static void CaptureFootholds()
        {
            var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
            if (!EditorApplication.isPlaying || game == null) return;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var type = typeof(SlimeVania.SlimeGame);
            var draw = type.GetMethod("Draw", bf);
            var camera = Camera.main;
            var p = game.Motor;
            Object.FindFirstObjectByType<SlimeVania.SlimeScenes>()?.Show(SlimeVania.SlimeScenes.Mode.None);
            Object.FindFirstObjectByType<SlimeVania.SlimeScreens>()?.Show(SlimeVania.SlimeScreens.Page.None);
            type.GetField("birth", bf)?.SetValue(game, 0);
            void Shot(string name)
            {
                draw.Invoke(game, null);
                camera.Render();
                var target = camera.targetTexture;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes("../Shots/" + name + ".png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            p.X = 187 * 16; p.Y = 13 * 16 - p.H; p.Vx = p.Vy = 0; p.Dir = 1;
            p.SetCheckpoint(p.X, p.Y);
            type.GetField("cameraX", bf)?.SetValue(game, 184.0 * 16);
            type.GetField("cameraY", bf)?.SetValue(game, 20.0);
            for (int t = 0; t < 40; t++) { game.Step(default); draw.Invoke(game, null); }
            Shot("foothold");
            game.Step(new SlimeVania.SlimeButtons { DashHit = true, Right = true });
            for (int t = 0; t < 8; t++) { draw.Invoke(game, null); game.Step(default); }
            Shot("dash");
            // 召喚: 一度乗っ取った扱いにして呼ぶ
            Object.FindFirstObjectByType<SlimeVania.SlimeMagicFx>()?.Clear();
            for (int t = 0; t < 40; t++) game.Step(default);
            typeof(SlimeVania.StageWorld).GetProperty("CanSummon").SetValue(game.World, true);
            game.Step(new SlimeVania.SlimeButtons { SummonHit = true });
            for (int t = 0; t < 34; t++) { game.Step(default); draw.Invoke(game, null); }
            Shot("summon_circle");
            for (int t = 0; t < 30; t++) { game.Step(default); draw.Invoke(game, null); }
            Shot("summon_steam");
            for (int t = 0; t < 62; t++) { game.Step(default); draw.Invoke(game, null); }
            Shot("summon_ally");
            System.IO.File.WriteAllText("../Shots/summon.txt", "ally=" + (game.World.Summoned != null) + " wait=" + game.World.SummonWait);
        }

        [MenuItem("Titan/Capture Title And Ending")]
        public static void CaptureScenes()
        {
            var scenes = Object.FindFirstObjectByType<SlimeVania.SlimeScenes>();
            if (!EditorApplication.isPlaying || scenes == null) return;
            var camera = Camera.main;
            void Shot(string name)
            {
                camera.transform.position = scenes.CameraCenter + new Vector3(0, 0, -10);
                camera.Render();
                var target = camera.targetTexture;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes("../Shots/" + name + ".png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            scenes.Show(SlimeVania.SlimeScenes.Mode.Title);
            for (int i = 0; i < 90; i++) scenes.Tick(1 / 60f, false, false);
            Shot("title");
            scenes.Show(SlimeVania.SlimeScenes.Mode.Ending);
            int[] at = { 300, 900, 1030, 1060, 1100, 1300, 1900, 3600, 4500 };
            int frame = 0, n = 0;
            for (; frame <= 4500 && n < at.Length; frame++)
            {
                scenes.Tick(1 / 60f, false, false);
                if (frame == at[n]) Shot("ending_" + n++);
            }
            scenes.Show(SlimeVania.SlimeScenes.Mode.Title);
        }

        [MenuItem("Titan/Debug Next Enemy")]
        public static void NextEnemy()
        {
            var game = Object.FindFirstObjectByType<SlimeVania.SlimeGame>();
            if (!EditorApplication.isPlaying || game == null) return;
            var list = game.World.Enemies;
            var e = list[next++ % list.Count];
            game.Motor.X = e.X - 60;
            game.Motor.Y = e.Y + e.H - 11;
            game.Motor.Vx = game.Motor.Vy = 0;
        }

        static string BossFight()
        {
            var mapText = System.IO.File.ReadAllText("Assets/Data/stage01.txt");
            var info = System.IO.File.ReadAllText("Assets/Data/stage01.json");
            var w = new SlimeVania.StageWorld(SlimeVania.SlimeGame.LoadMap(mapText, info), mapText);
            var p = w.Player;
            p.X = 189 * 16; p.Y = 12 * 16;
            var states = new System.Collections.Generic.List<string>();
            int t = 0, minHp = 100;
            for (; t < 20000 && !w.Cleared; t++)
            {
                // 5秒ごとに舌と同じ打撃を入れる代わりに、直接ダメージを与えて全状態を通す。
                w.Step(default);
                if (w.Boss != null && !states.Contains(w.BossState.ToString())) states.Add(w.BossState.ToString());
                minHp = System.Math.Min(minHp, p.Hp);
                if (t % 60 == 0) w.DamageBoss(10, 1);
            }
            var result = "cleared=" + w.Cleared + " ticks=" + t + " states=" + string.Join(",", states) + " deaths=" + p.Deaths + " minHp=" + minHp;
            // 舌の打撃がボスに届くか。
            w = new SlimeVania.StageWorld(SlimeVania.SlimeGame.LoadMap(mapText, info), mapText);
            p = w.Player;
            p.X = 189 * 16; p.Y = 12 * 16;
            for (int i = 0; i < 152; i++) w.Step(default);
            if (w.Boss == null) return result + " boss=none";
            p.X = w.Boss.X - 30; p.Y = w.Boss.Y + w.Boss.H - 11; p.Dir = 1;
            int hp = w.Boss.Hp;
            w.Step(new SlimeVania.SlimeButtons { AttackHit = true });
            for (int i = 0; i < 16; i++) w.Step(default);
            result += " tongueDamage=" + (hp - w.Boss.Hp) + " arenaLocked=" + w.ArenaLocked;
            // 画面の外へ出ないか(絵の中心が画面の端から80ドット以内に入らない)
            w = new SlimeVania.StageWorld(SlimeVania.SlimeGame.LoadMap(mapText, info), mapText);
            p = w.Player;
            p.X = 189 * 16; p.Y = 13 * 16 - p.H;
            double minC = 1e9, maxC = -1e9;
            for (int i = 0; i < 4000 && !w.Cleared; i++)
            {
                w.Step(default);
                if (w.Boss == null) continue;
                double c = w.Boss.X + w.Boss.W / 2 - w.ArenaCameraX;
                minC = System.Math.Min(minC, c); maxC = System.Math.Max(maxC, c);
            }
            result += $" bossCenterOnScreen={minC:0}..{maxC:0}";
            // 飛び越え: 歩いているボスの左から、右へ走りながらジャンプ
            w = new SlimeVania.StageWorld(SlimeVania.SlimeGame.LoadMap(mapText, info), mapText);
            p = w.Player;
            p.X = 189 * 16; p.Y = 13 * 16 - p.H;
            for (int i = 0; i < 155; i++) w.Step(default);
            var bb = w.Boss;
            p.X = bb.X - 30; p.Y = 13 * 16 - p.H; p.Vx = 0; p.Vy = 0;
            int before = p.Hp;
            bool over = false;
            for (int i = 0; i < 90; i++)
            {
                w.Step(new SlimeVania.SlimeButtons { Right = true, Jump = i < 24, JumpHit = i == 0, Float = i > 18 });
                if (p.X > bb.X + bb.W) { over = true; break; }
            }
            return result + $" jumpOver={over} hpLost={before - p.Hp}";
        }

        static string Moves()
        {
            var mapText = System.IO.File.ReadAllText("Assets/Data/stage01.txt");
            var info = System.IO.File.ReadAllText("Assets/Data/stage01.json");
            SlimeVania.StageWorld Fresh() => new SlimeVania.StageWorld(SlimeVania.SlimeGame.LoadMap(mapText, info), mapText);
            var log = new System.Text.StringBuilder();
            // 3段攻撃: わら人形の前で3回押す
            var w = Fresh();
            var d = w.Enemies.Find(e => e.Kind == SlimeVania.EnemyKind.Dummy);
            var p = w.Player;
            p.X = d.X - 22; p.Y = d.Y + d.H - p.H; p.Dir = 1;
            for (int i = 0; i < 20; i++) w.Step(default);
            int hp = d.Hp, maxCombo = 0;
            for (int i = 0; i < 60; i++)
            {
                w.Step(new SlimeVania.SlimeButtons { AttackHit = i % 10 == 0 && i < 30 });
                maxCombo = System.Math.Max(maxCombo, w.ComboCount);
            }
            log.Append($"combo={maxCombo} dummyDamage={hp - d.Hp}");
            // 体当たり
            w = Fresh();
            d = w.Enemies.Find(e => e.Kind == SlimeVania.EnemyKind.Dummy);
            p = w.Player;
            p.X = d.X - 60; p.Y = d.Y + d.H - p.H; p.Dir = 1;
            for (int i = 0; i < 20; i++) w.Step(default);
            hp = d.Hp;
            double x0 = p.X;
            w.Step(new SlimeVania.SlimeButtons { DashHit = true, Right = true });
            for (int i = 0; i < 20; i++) w.Step(default);
            log.Append($" dashMoved={p.X - x0:0} dashDamage={hp - d.Hp}");
            // 下攻撃
            w = Fresh();
            d = w.Enemies.Find(e => e.Kind == SlimeVania.EnemyKind.Dummy);
            p = w.Player;
            p.X = d.X + d.W / 2 - 6; p.Y = d.Y - 60; p.Vy = 0; p.OnGround = false;
            hp = d.Hp;
            w.Step(new SlimeVania.SlimeButtons { Down = true, AttackHit = true });
            for (int i = 0; i < 30; i++) w.Step(new SlimeVania.SlimeButtons { Down = true });
            log.Append($" plungeDamage={hp - d.Hp}");
            // バックステップ
            w = Fresh();
            p = w.Player;
            for (int i = 0; i < 30; i++) w.Step(default);
            p.Dir = 1; x0 = p.X;
            w.Step(new SlimeVania.SlimeButtons { BackHit = true });
            for (int i = 0; i < 25; i++) w.Step(default);
            log.Append($" backMoved={p.X - x0:0}");
            // 乗っ取り: 騎士をひざまずかせてからぱく
            w = Fresh();
            var k = w.Enemies.Find(e => e.Kind == SlimeVania.EnemyKind.Knight);
            p = w.Player;
            k.Hp = 1;
            w.DamageEnemy(k, 5, 1, true);
            p.X = k.X - 20; p.Y = k.Y + k.H - p.H; p.Dir = 1;
            w.Step(new SlimeVania.SlimeButtons { AttackHit = true });
            bool hosted = w.Host == k;
            w.Step(new SlimeVania.SlimeButtons { AttackHit = true });
            for (int i = 0; i < 5; i++) w.Step(default);
            int slash = w.SlashTime;
            w.Step(new SlimeVania.SlimeButtons { SplitHit = true });
            log.Append($" possess={hosted} slash={slash > 0} exit={w.Host == null && k.Dead}");
            // 巨大化: 水へ入れる
            w = Fresh();
            p = w.Player;
            p.X = 53 * 16; p.Y = 6 * 16; p.Vy = 0;
            int giant = 0;
            for (int i = 0; i < 120 && giant == 0; i++) { w.Step(default); giant = w.GiantTime; }
            for (int i = 0; i < 60; i++) w.Step(default);
            double scale = w.GiantScale;
            for (int i = 0; i < SlimeVania.StageWorld.GiantTicks; i++) w.Step(default);
            log.Append($" giant={giant > 0} scale={scale:0.0} giantEnded={w.GiantTime == 0}");
            return log.ToString();
        }

        static string Tongue()
        {
            var mapText = System.IO.File.ReadAllText("Assets/Data/stage01.txt");
            var info = System.IO.File.ReadAllText("Assets/Data/stage01.json");
            var w = new SlimeVania.StageWorld(SlimeVania.SlimeGame.LoadMap(mapText, info), mapText);
            var e = w.Enemies.Find(a => a.Kind == SlimeVania.EnemyKind.Rat);
            var p = w.Player;
            p.X = e.X - 28; p.Y = e.Y + e.H - 11; p.Dir = 1;
            for (int t = 0; t < 5; t++) w.Step(default);
            p.X = e.X - 24; p.Dir = 1;
            w.Step(new SlimeVania.SlimeButtons { AttackHit = true });
            for (int t = 0; t < 40 && !e.Dead; t++) w.Step(default);
            return "ratAbsorbed=" + e.Dead + " hp=" + p.Hp;
        }

        static string Enemies()
        {
            var mapText = System.IO.File.ReadAllText("Assets/Data/stage01.txt");
            var info = System.IO.File.ReadAllText("Assets/Data/stage01.json");
            System.Func<SlimeVania.StageWorld> make = () => new SlimeVania.StageWorld(SlimeVania.SlimeGame.LoadMap(mapText, info), mapText);
            var log = new System.Text.StringBuilder();
            var w = make();
            foreach (var e in w.Enemies) log.AppendLine("spawn " + e.Kind + " x=" + e.X + " y=" + e.Y);
            // 各種の敵の横に立ち続けて、被弾するか・例外が出ないかを見る。
            foreach (SlimeVania.EnemyKind kind in System.Enum.GetValues(typeof(SlimeVania.EnemyKind)))
            {
                w = make();
                var e = w.Enemies.Find(a => a.Kind == kind);
                if (e == null) { log.AppendLine(kind + " none"); continue; }
                var p = w.Player;
                p.X = e.X - 40; p.Y = e.Y + e.H - 11;
                p.SetCheckpoint(p.X, p.Y);
                int low = 100, firstHit = -1;
                var states = new System.Collections.Generic.List<string>();
                for (int t = 0; t < 600; t++)
                {
                    w.Step(default);
                    if (p.Hp < low) { low = p.Hp; if (firstHit < 0) firstHit = t; }
                    if (!states.Contains(e.State.ToString())) states.Add(e.State.ToString());
                }
                log.AppendLine(kind + " firstHit=" + firstHit + " minHp=" + low + " states=" + string.Join(",", states) + " endY=" + e.Y);
                int hits = 0;
                for (int t = 0; t < 4000 && !e.Dead && e.Hp > 0 && e.DownTime == 0; t++)
                {
                    int hp = e.Hp;
                    w.DamageEnemy(e, 10, -e.Dir, true);
                    if (e.Hp < hp) hits++;
                    w.Step(default);
                }
                log.AppendLine(kind + " stompsToDefeat=" + hits + " dead=" + e.Dead + " down=" + (e.DownTime > 0) + " fall=" + (e.FallTime > 0));
            }
            return log.ToString();
        }
        static string Motion()
        {
SlimeVania.SlimeMotor.JumpScale = 1;
// HTML版の記録(motion_oracle.txt)とC#のSlimeMotorを全コマ照合する。
// 実行(Projectフォルダで): unity command script eval --file ../Tools/compare_motion.cs --project-path "$PWD"
var C = System.Globalization.CultureInfo.InvariantCulture;
var lines = System.IO.File.ReadAllLines("../Tools/motion_oracle.txt");
var map = SlimeVania.SlimeGame.LoadMap(
    System.IO.File.ReadAllText("Assets/Data/stage01.txt"), System.IO.File.ReadAllText("Assets/Data/stage01.json"));

var head = lines[0].Split(' ');
int mapDiff = 0;
for (int y = 0; y < map.Rows; y++)
    for (int x = 0; x < map.Columns; x++)
        if ((int)map.At(x, y) != System.Convert.ToInt32(head[3][y * map.Columns + x].ToString(), 16)) mapDiff++;

SlimeVania.SlimeMotor motor = null;
string name = "";
int cases = 0, frames = 0, matched = 0, failedCases = 0, previous = 0;
bool failed = false;
var report = new System.Text.StringBuilder();
for (int i = 1; i < lines.Length; i++)
{
    var p = lines[i].Split(' ');
    if (p[0] == "CASE")
    {
        name = p[1];
        motor = new SlimeVania.SlimeMotor(map, double.Parse(p[2], C), double.Parse(p[3], C));
        cases++; previous = 0; failed = false;
        continue;
    }
    int m = int.Parse(p[0]);
    var input = new SlimeVania.SlimeButtons
    {
        Left = (m & 1) != 0, Right = (m & 2) != 0, Up = (m & 4) != 0, Down = (m & 8) != 0,
        Jump = (m & 16) != 0, Float = (m & 32) != 0,
        JumpHit = (m & 64) != 0 || ((m & 16) != 0 && (previous & 16) == 0)
    };
    previous = m;
    motor.Step(input); motor.Animate(input);
    frames++;
    var got = new double[] { motor.X, motor.Y, motor.Vx, motor.Vy, motor.OnGround ? 1 : 0, motor.H,
        motor.Seeping ? 1 : 0, motor.FloatGauge, motor.SquashX, motor.SquashY };
    int bad = -1;
    for (int k = 0; k < got.Length; k++)
        if (System.Math.Abs(got[k] - double.Parse(p[k + 1], C)) > 1e-7) { bad = k; break; }
    if (bad < 0) { matched++; continue; }
    if (!failed)
    {
        failed = true; failedCases++;
        if (failedCases <= 8)
            report.AppendLine(name + " line " + i + " field " + bad + " html=" + p[bad + 1] + " unity=" + got[bad].ToString(C));
    }
}
SlimeVania.SlimeMotor.JumpScale = System.Math.Sqrt(1.2);
return "mapDiff=" + mapDiff + " cases=" + cases + " failedCases=" + failedCases + " frames=" + frames
    + " matched=" + matched + "\n" + report;

        }
        static string Stage()
        {
SlimeVania.SlimeMotor.JumpScale = 1;
// HTML版の記録(stage_oracle.txt)とC#のStageWorldを全コマ照合する。
// 実行(Projectフォルダで): unity command script eval --file ../Tools/compare_stage.cs --project-path "$PWD"
var C = System.Globalization.CultureInfo.InvariantCulture;
var mapText = System.IO.File.ReadAllText("Assets/Data/stage01.txt");
var info = System.IO.File.ReadAllText("Assets/Data/stage01.json");
SlimeVania.StageWorld world = null;
string name = "";
int cases = 0, frames = 0, matched = 0, failedCases = 0, previous = 0;
bool failed = false;
var report = new System.Text.StringBuilder();
var lines = System.IO.File.ReadAllLines("../Tools/stage_oracle.txt");
for (int i = 0; i < lines.Length; i++)
{
    var p = lines[i].Split(' ');
    if (p[0] == "CASE")
    {
        name = p[1];
        world = new SlimeVania.StageWorld(SlimeVania.SlimeGame.LoadMap(mapText, info), mapText, false);
        var start = world.Player;
        start.X = double.Parse(p[2], C); start.Y = double.Parse(p[3], C);
        start.SetCheckpoint(start.X, start.Y);
        cases++; previous = 0; failed = false;
        continue;
    }
    int m = int.Parse(p[0]);
    var input = new SlimeVania.SlimeButtons
    {
        Left = (m & 1) != 0, Right = (m & 2) != 0, Up = (m & 4) != 0, Down = (m & 8) != 0,
        Jump = (m & 16) != 0, Float = (m & 32) != 0,
        JumpHit = (m & 64) != 0 || ((m & 16) != 0 && (previous & 16) == 0),
        SplitHit = (m & 128) != 0 && (previous & 128) == 0
    };
    previous = m;
    world.Step(input);
    frames++;
    var pl = world.Player;
    var ch = world.Chibi;
    int plates = 0, locks = 0, gates = 0, items = 0, chests = 0;
    for (int k = 0; k < world.Plates.Count; k++) if (world.Plates[k].On) plates |= 1 << k;
    for (int k = 0; k < world.Locks.Count; k++) if (world.Locks[k].Done) locks |= 1 << k;
    for (int k = 0; k < world.Gates.Count; k++) if (world.Gates[k].Opening) gates |= 1 << k;
    foreach (var item in world.Items) if (item.Dead) items++;
    foreach (var chest in world.Chests) if (chest.Used) chests++;
    var got = new double[] { pl.X, pl.Y, pl.Vx, pl.Vy, pl.OnGround ? 1 : 0, pl.H, pl.InMachine ? 2 : pl.Seeping ? 1 : 0,
        ch != null ? 1 : 0, ch != null ? ch.X : 0, ch != null ? ch.Y : 0, plates, locks, gates, world.Checkpoint,
        items, chests, world.Lifts.Count > 0 ? world.Lifts[0].X : 0, pl.SquashX };
    int bad = -1;
    for (int k = 0; k < got.Length; k++)
        if (System.Math.Abs(got[k] - double.Parse(p[k + 1], C)) > 1e-7) { bad = k; break; }
    if (bad < 0) { matched++; continue; }
    if (!failed)
    {
        failed = true; failedCases++;
        if (failedCases <= 8)
            report.AppendLine(name + " line " + i + " field " + bad + " html=" + p[bad + 1] + " unity=" + got[bad].ToString(C));
    }
}
SlimeVania.SlimeMotor.JumpScale = System.Math.Sqrt(1.2);
return "cases=" + cases + " failedCases=" + failedCases + " frames=" + frames + " matched=" + matched + "\n" + report;

        }
    }
}
