using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SlimeVania.EditorTools
{
    /// <summary>Main.unity を毎回ゼロから作り直す（冪等）。シーンは手で編集しない。</summary>
    public static class SceneBuilder
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const int LastStage = 7;
        static string PathOf(int number) => number == 1 ? ScenePath : $"Assets/Scenes/Stage{number:00}.unity";
        static string art = "Stage01", data = "stage01";

        [MenuItem("Titan/Build Main Scene")]
        public static void Build()
        {
            // 面ごとに1シーン。最後に1面を作るので、終わると Main が開いている。
            for (int number = LastStage; number >= 1; number--) BuildScene(number);
            EditorBuildSettings.scenes = Enumerable.Range(1, LastStage)
                .Select(number => new EditorBuildSettingsScene(PathOf(number), true)).ToArray();
        }

        static void BuildScene(int number)
        {
            art = $"Stage{number:00}";
            data = $"stage{number:00}";
            var path = PathOf(number);
            if (EditorApplication.isPlaying)
                throw new System.InvalidOperationException("Play中はシーンを作り直せません");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var world = NewCamera("WorldCamera", new Color32(0x0b, 0x0a, 0x12, 0xff), ~(1 << 5), 0);
            world.transform.position = new Vector3(0, 0, -10);
            world.tag = "MainCamera";
            world.gameObject.AddComponent<AudioListener>();

            // 画面の余白を黒で塗るだけのカメラ。ワールドは描かない。
            NewCamera("PresentCamera", Color.black, 0, 1);

            var canvasObject = new GameObject("ScreenCanvas", typeof(Canvas));
            canvasObject.layer = 5;
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;

            var viewObject = new GameObject("View", typeof(RawImage));
            viewObject.layer = 5;
            viewObject.transform.SetParent(canvasObject.transform, false);
            var view = viewObject.GetComponent<RawImage>();
            view.raycastTarget = false;
            view.rectTransform.sizeDelta = new Vector2(PixelScreen.Width, PixelScreen.Height);

            new GameObject("PixelScreen").AddComponent<PixelScreen>().Bind(world, view);

            BuildPlayer(world);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, path);
            AssetDatabase.SaveAssets();
            Debug.Log("Built " + path);
        }

        static Camera NewCamera(string name, Color background, int mask, float depth)
        {
            var camera = new GameObject(name).AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            camera.cullingMask = mask;
            camera.depth = depth;
            camera.orthographic = true;
            camera.orthographicSize = PixelScreen.Height * 0.5f;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            return camera;
        }

        // 地形(512px分割)を、HTMLの座標を上下反転して並べる。
        static void BuildStage()
        {
            var root = new GameObject("Stage").transform;
            foreach (var layer in new[] { ("terrain", 0), ("breakable", 1) })
            {
                for (int i = 0; i < 16; i++)
                {
                    var path = $"Assets/Art/{art}/{layer.Item1}_{i:00}.png";
                    if (!File.Exists(path)) continue;
                    var sprite = Load<Sprite>(path);
                    var position = new Vector3(i * 512 + sprite.rect.width / 2f, -sprite.rect.height / 2f, 0);
                    Place(root, sprite, position, layer.Item2);
                }
            }
        }

        // 背景3層と、仕掛け・小物の画像一覧をStageViewへ渡す。
        static StageView BuildView(TextAsset info)
        {
            var view = new GameObject("StageView").AddComponent<StageView>();
            var layers = new SpriteRenderer[3];
            for (int i = 0; i < layers.Length; i++)
            {
                layers[i] = new GameObject("Background" + i, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                layers[i].transform.SetParent(view.transform, false);
                layers[i].sprite = Load<Sprite>($"Assets/Art/{art}/bg_{i}.png");
                layers[i].sortingOrder = -30 + i;
            }
            var library = Directory.GetFiles("Assets/Art/Objects", "*.png")
                .Select(p => Load<Sprite>(p.Replace('\\', '/')))
                .Append(Load<Sprite>("Assets/Art/Slime/chibi.png"))
                .Concat(Directory.GetFiles("Assets/Art/Enemies", "*.png").Select(p => Load<Sprite>(p.Replace('\\', '/'))))
                .Append(Load<Sprite>("Assets/Art/Boss01/warden_B.png"))
                .Concat(Directory.GetFiles($"Assets/Art/{art}", "deco_*.png").Select(p => Load<Sprite>(p.Replace('\\', '/'))))
                .ToArray();
            view.BindBoss(Load<TextAsset>("Assets/Data/warden_frames.json"));
            view.Bind(info, layers, library);
            return view;
        }

        static void Place(Transform parent, Sprite sprite, Vector3 position, int order)
        {
            var renderer = new GameObject(sprite.name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.transform.localPosition = position;
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
        }

        static void BuildPlayer(Camera world)
        {
            var map = Load<TextAsset>($"Assets/Data/{data}.txt");
            var info = Load<TextAsset>($"Assets/Data/{data}.json");
            BuildStage();
            var view = BuildView(info);

            var slime = new GameObject("Slime").transform;
            var body = new GameObject("Body", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            body.transform.SetParent(slime, false);
            // 画像48x32の中で足元は(24,28)。中心から12ドット上げて、足元を親の原点に合わせる。
            body.transform.localPosition = new Vector3(0, 12, 0);
            body.sortingOrder = 10;
            body.sprite = Load<Sprite>("Assets/Art/Slime/idle.png");

            var poses = new[] { "idle", "happy", "wow", "sleep", "seep" }
                .Select(n => Load<Sprite>($"Assets/Art/Slime/{n}.png")).ToArray();
            var clips = new[] { "jump", "land", "landS", "seep", "pop", "float", "hurt", "puni" }
                .Select(n => Load<AudioClip>($"Assets/Audio/SFX/{n}.wav")).ToArray();

            var game = new GameObject("SlimeGame", typeof(AudioSource)).AddComponent<SlimeGame>();
            var speaker = game.GetComponent<AudioSource>();
            speaker.playOnAwake = false;
            game.Bind(map, info, world, slime, body, poses, speaker, clips);
            // WorldEventの順: Coin, Drop, Chest, Check, Plate, Gate, Machine, Split, Merge
            System.Func<string, AudioClip> sfx = n => n == null ? null : Load<AudioClip>($"Assets/Audio/SFX/{n}.wav");
            game.BindStageOne(
                new[] { "title.wav", "ch1_stage.ogg", "ch1_boss.ogg" }.Select(n => Load<AudioClip>($"Assets/Audio/BGM/{n}")).ToArray(),
                new[] { "bossIn", null, "landS", "tele", "bossIn", "crumble", "shock", "shield", "shock", "bossDie", "bell" }
                    .Select(sfx).ToArray(),
                new[] { "sv_start", "sv_boss", "sv_win", "sv_dead" }
                    .Select(n => Load<AudioClip>($"Assets/Audio/Voice/{n}.wav")).ToArray());
            // 声は置いてあるものだけ使う(無い声は鳴らさないだけ)。
            var voices = Directory.GetFiles("Assets/Audio/Voice", "*.wav")
                .Select(p => Load<AudioClip>(p.Replace('\\', '/'))).ToArray();
            game.gameObject.AddComponent<SlimeSound>().Bind(voices,
                new[] { "tele", "squeak", "bat", "ghost", "metal", "clang", "hitBig", "menu", "cancel", "ok",
                    "bell", "puni", "scrape", "B5_stomp", "pierce", "pop", "charm", "scythe", "crumble", "gain", "meteor", "metalTick" }
                    .Select(sfx).ToArray());
            game.BindOpening(Load<Sprite>("Assets/Art/Opening/goddess.png"), Load<Sprite>("Assets/Art/Opening/tear.png"),
                Load<Sprite>("Assets/Art/Opening/tear_small.png"));
            game.BindTitle(new[] { 0, 1, 2 }.Select(i => Load<Sprite>($"Assets/Art/Stage01/bg_{i}.png")).ToArray(),
                Load<Sprite>("Assets/Art/Opening/goddess_title.png"), Load<Sprite>("Assets/Art/Slime/blink.png"),
                Load<Sprite>("Assets/Art/Opening/moon_calm.png"), Load<Sprite>("Assets/Art/Opening/moon_blood.png"),
                Load<Sprite>("Assets/Art/Opening/moon_blood_title.png"));
            game.BindStrikes(new[] { "suck", "hit", "kill", "absorb", "hurt" }
                .Select(n => Load<AudioClip>($"Assets/Audio/SFX/{n}.wav")).ToArray());
            game.BindStage(view, new[] { "coin", "drop", "chest", "check", "clang", "gate", "absorb", "split", "merge" }
                .Select(n => Load<AudioClip>($"Assets/Audio/SFX/{n}.wav")).ToArray());
        }

        static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new FileNotFoundException("素材がありません: " + path);
            return asset;
        }
    }
}
