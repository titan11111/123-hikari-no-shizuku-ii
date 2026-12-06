using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace SlimeVania
{
    /// <summary>タイトル・一時停止・やられた・クリアの画面と、看板の文、ボスのHP。</summary>
    public sealed class SlimeScreens : MonoBehaviour
    {
        public enum Page { None, Title, Pause, Dead, Clear, Shop }

        public Page Current { get; private set; }
        /// <summary>いまの面の番号(クリア画面の文に使う)。</summary>
        public int Stage = 1;
        /// <summary>画面を出してすぐの誤操作を防ぐ。</summary>
        public bool Ready => wait <= 0;

        StageWorld world;
        readonly List<(float x, string text)> signs = new List<(float, string)>();
        Image shade, signBack, bossBack, bossFill, barTop, barBottom;
        Text card, cardSub, talk;
        string talkText;
        /// <summary>武器屋のそばの案内。null で消す。</summary>
        public void Talk(string text) => talkText = text;
        int cardTime;
        Text title, body, sign, banner, bossName;
        float wait;
        int bannerTime;

        public void Create(StageWorld stage, string stageInfo)
        {
            world = stage;
            int start = stageInfo.IndexOf("\"signs\"", StringComparison.Ordinal), end = stageInfo.IndexOf("\"gifts\"", StringComparison.Ordinal);
            foreach (Match m in Regex.Matches(stageInfo.Substring(start, end - start), "\\[\\s*(\\d+),\\s*\"((?:[^\"\\\\]|\\\\.)*)\""))
            {
                var lines = new List<string>(m.Groups[2].Value.Split(new[] { "\\n" }, StringSplitOptions.None));
                // まだ無い「のっとり」の案内は出さない。
                lines.RemoveAll(l => l.Contains("のりうつ") || l.Contains("ひびわれ"));
                if (lines.Count == 0) continue;
                var text = string.Join("\n", lines).Replace("（PCはC）", "").Replace("B：", "Z：").Replace("Y で", "C で");
                signs.Add((int.Parse(m.Groups[1].Value) * 16 + 8, text));
            }

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(768, 432);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            GameFrame.Fit(gameObject, new Vector2(768, 432));

            signBack = Box("signBack", new Vector2(0, 150), new Vector2(520, 66), new Color(0, 0, .05f, .75f));
            sign = Label(new Vector2(0, 150), 20, Color.white);
            bossBack = Box("bossBack", new Vector2(0, -158), new Vector2(404, 14), new Color(0, 0, 0, .8f));
            bossFill = Box("bossFill", new Vector2(-200, -158), new Vector2(400, 10), new Color(.9f, .2f, .25f));
            bossFill.rectTransform.pivot = new Vector2(0, .5f);
            bossName = Label(new Vector2(0, -138), 18, Color.white);
            banner = Label(new Vector2(0, 60), 44, new Color(1f, .85f, .6f));
            barTop = Box("barTop", new Vector2(0, 216), new Vector2(2000, 0), Color.black);
            barBottom = Box("barBottom", new Vector2(0, -216), new Vector2(2000, 0), Color.black);
            cardSub = Label(new Vector2(0, -28), 18, new Color(.75f, .8f, 1f));
            card = Label(new Vector2(0, 14), 56, new Color(1f, .9f, .85f));
            talk = Label(new Vector2(0, -100), 16, new Color(.9f, .92f, 1f));
            shade = Box("shade", Vector2.zero, new Vector2(2000, 1200), new Color(.01f, 0, .04f, .78f));
            title = Label(new Vector2(0, 118), 48, new Color(.55f, .85f, 1f));
            body = Label(new Vector2(0, -70), 20, Color.white);
        }

        int pauseTab;
        static readonly string[] PauseTabs = { "じょうたい", "わざ", "まほう", "そうさ" };

        /// <summary>ポーズ中の ← → で、ページを切り替える。</summary>
        public void TurnPause(int step)
        {
            if (Current != Page.Pause) return;
            pauseTab = (pauseTab + step + PauseTabs.Length) % PauseTabs.Length;
            PauseText();
        }

        void PauseText()
        {
            title.text = "ひとやすみ";
            var head = "";
            for (int i = 0; i < PauseTabs.Length; i++) head += i == pauseTab ? "【" + PauseTabs[i] + "】" : "　" + PauseTabs[i] + "　";
            string page;
            if (pauseTab == 0)
            {
                var p = world.Player;
                string summon = !world.CanSummon ? "まだ(騎士を一度 乗っ取ると覚える)"
                    : world.Summoned != null ? "召喚中" : world.SummonWait > 0 ? "あと " + (world.SummonWait / 60 + 1) + " 秒" : "つかえる";
                page = "HP " + p.Hp + " / " + SlimeMotor.MaxHp + "\n必殺ゲージ " + world.Gauge + " / " + StageWorld.GaugeMax
                    + (world.Gauge >= StageWorld.GaugeMax ? "(超必殺OK)" : "") + "\n銀貨 " + world.Silver
                    + "\n召喚：" + summon
                    + "\nのっとり：" + (world.Host != null ? "騎士の中" : "なし")
                    + "\n巨大化：" + (world.GiantTime > 0 ? "あと " + (world.GiantTime / 60 + 1) + " 秒" : "なし")
                    + "\nふたりであそぶ：" + (world.TwoPlayer ? "オン" : "オフ");
            }
            else if (pauseTab == 1)
                page = "のっとり(舌)　Z / B　(連打で3段)\n下攻撃　空中で↓+Z / ↓+B\n体当たり　→→ / R\nバックステップ　V / L\n弱った敵に当てると　乗っ取る\nぶんれつ　C / Y　　ふわり　X / X\n巨大化　水に入ると30秒";
            else if (pauseTab == 2)
                page = "まほう　ZR / まほうボタン\nまほう切替　ZL / かえる(波動→炎→雷→氷)\n必殺　満タンで ZR長押し(つづけて超必殺)\nキーボード　A波動 S炎 ↑S雷 ↓S氷 D必殺\n召喚　F / 右スティック押し込み / よぶ\n乗っ取り　弱った敵に舌(Z / B)\nまほうをえらぶ　SELECT(−) / I";
            else
                page = "移動　← → / スティック・十字\nジャンプ　↑ / A\nしゃがむ　↓(長押しで しみこむ)\nK：キー表示　H：画面ボタン　Tab：FPS表示";
            body.text = head + "\n(← → で切り替え)\n\n" + page + "\n\nP / ＋ で もどる　(表記：キー / パッド)";
        }

        public void Show(Page page)
        {
            Current = page;
            wait = page == Page.None ? 0 : .6f;
            bool on = page != Page.None;
            shade.enabled = title.enabled = body.enabled = on;
            shade.color = new Color(.01f, 0, .04f, page == Page.Title ? .88f : .72f);
            switch (page)
            {
                case Page.Title:
                    // 絵と文字は SlimeScenes が出す。ここは入力を待つだけ。
                    shade.enabled = title.enabled = body.enabled = false;
                    title.text = "";
                    body.text = "";
                    break;
                case Page.Pause:
                    pauseTab = 0;
                    PauseText();
                    break;
                case Page.Dead:
                    title.text = "しずくが こぼれた…";
                    body.text = "Z か ↑ で さいごの像から";
                    break;
                case Page.Shop:
                    shopIndex = 0;
                    shopNote = "銀貨で スライムを きたえてやろう… カタカタ";
                    ShopText();
                    break;
                case Page.Clear:
                    PickRewards();
                    ClearText();
                    break;
            }
        }

        public void Delay(float seconds) => wait -= seconds;

        // ---- 骸骨の武器屋 ----
        int shopIndex;
        string shopNote;

        /// <summary>店の品: 0〜3=体の強化、10+n=持っている武器、-1=やめる。</summary>
        List<int> ShopRows()
        {
            var rows = new List<int>();
            for (int i = 0; i < Progress.Kinds; i++) rows.Add(i);
            for (int i = 0; i < Progress.Arms; i++) if (Progress.Arm(i) > 0) rows.Add(10 + i);
            rows.Add(-1);
            return rows;
        }

        public void ShopMove(int step)
        {
            int n = ShopRows().Count;
            shopIndex = (shopIndex + step + n) % n;
            ShopText();
        }

        /// <summary>決定。true なら店を閉じる。</summary>
        public bool ShopPick(out bool bought)
        {
            bought = false;
            int k = ShopRows()[shopIndex];
            if (k < 0) return true;
            if (k >= 10)
            {
                int a = k - 10;
                if (Progress.Arm(a) >= Progress.MaxLevel) shopNote = "もう さいだい だ";
                else if (Progress.BuyArm(a)) { bought = true; shopNote = "まいど… " + Progress.ArmNames[a] + " Lv" + Progress.Arm(a); }
                else shopNote = "たりねぇな… あと " + (Progress.ArmPrice(a) - Progress.Silver);
                ShopText();
                return false;
            }
            if (Progress.Level(k) >= Progress.MaxLevel) shopNote = "それ以上は きたえられん";
            else if (Progress.Buy(k)) { bought = true; shopNote = Progress.Names[k] + " が あがった！ " + Progress.Effects[k]; if (k == 0) world.Player.Heal(20); }
            else shopNote = "銀貨が たりんぞ… あと " + (Progress.Price(k) - Progress.Silver);
            ShopText();
            return false;
        }

        void ShopText()
        {
            title.text = "骸骨の武器屋";
            var sb = new System.Text.StringBuilder();
            sb.Append("銀貨 ").Append(Progress.Silver).Append("\n\n");
            var rows = ShopRows();
            for (int r = 0; r < rows.Count; r++)
            {
                int i = rows[r];
                sb.Append(r == shopIndex ? "▶ " : "　 ");
                if (i < 0) { sb.Append("やめる\n"); continue; }
                bool arm = i >= 10;
                int lv = arm ? Progress.Arm(i - 10) : Progress.Level(i);
                int price = arm ? Progress.ArmPrice(i - 10) : Progress.Price(i);
                sb.Append(arm ? "◆" + Progress.ArmNames[i - 10] : Progress.Names[i]).Append("  ").Append(new string('■', lv)).Append(new string('□', Progress.MaxLevel - lv));
                sb.Append(lv >= Progress.MaxLevel ? "  さいだい" : "  " + price + "枚").Append("\n");
            }
            sb.Append("\n").Append(shopNote).Append("\n↑↓ えらぶ　Z きたえる");
            body.text = sb.ToString();
        }

        // ---- クリアのごほうび: 3つから1つ ----
        readonly List<int> rewards = new List<int>();
        int rewardIndex;

        void PickRewards()
        {
            rewards.Clear();
            rewardIndex = 0;
            // HTML版 openReward: 武器(新しく得る/Lv+1)を中心に3つ。未所持の バズーカ・レーザーは3面から。体の強化も候補に入る。
            var arms = new List<int>();
            for (int i = 0; i < Progress.Arms; i++)
            {
                if (Progress.Arm(i) >= Progress.MaxLevel) continue;
                if (Progress.Arm(i) == 0 && i >= 3 && Stage < 3) continue;
                arms.Add(10 + i);
            }
            var body = new List<int>();
            for (int i = 0; i < Progress.Kinds; i++) if (Progress.Level(i) < Progress.MaxLevel) body.Add(i);
            var random = new System.Random(Stage * 31 + Progress.Silver);
            // 2つは武器から、1つは体から(足りなければ残りから)
            while (arms.Count > 0 && rewards.Count < 2) { int j = random.Next(arms.Count); rewards.Add(arms[j]); arms.RemoveAt(j); }
            while (body.Count > 0 && rewards.Count < 3) { int j = random.Next(body.Count); rewards.Add(body[j]); body.RemoveAt(j); }
            while (arms.Count > 0 && rewards.Count < 3) { int j = random.Next(arms.Count); rewards.Add(arms[j]); arms.RemoveAt(j); }
        }

        public void ClearTurn(int step)
        {
            if (rewards.Count == 0) return;
            rewardIndex = (rewardIndex + step + rewards.Count) % rewards.Count;
            ClearText();
        }

        /// <summary>選んだごほうびで強化する。</summary>
        public void ClearTake()
        {
            if (rewards.Count > 0)
            {
                int k = rewards[rewardIndex];
                if (k >= 10) Progress.RaiseArm(k - 10); else Progress.Raise(k);
            }
            rewards.Clear();
        }

        void ClearText()
        {
            title.text = Stage >= 7 ? "きょうそを たおした！" : "STAGE " + Stage + " クリア！";
            var sb = new System.Text.StringBuilder();
            sb.Append(world.BossName).Append("を たおした　銀貨 ").Append(Progress.Silver).Append("\n\n失われた力を ひとつ えらべ\n");
            for (int i = 0; i < rewards.Count; i++)
            {
                int k = rewards[i];
                string name = k >= 10 ? "◆" + Progress.ArmNames[k - 10] + (Progress.Arm(k - 10) == 0 ? " NEW" : " Lv" + Progress.Arm(k - 10) + "→" + (Progress.Arm(k - 10) + 1)) : Progress.Names[k] + " Lv" + Progress.Level(k) + "→" + (Progress.Level(k) + 1);
                sb.Append(i == rewardIndex ? "▶【 " : "　　 ").Append(name).Append(i == rewardIndex ? " 】\n" : "\n");
            }
            if (rewards.Count > 0)
            {
                int k = rewards[rewardIndex];
                sb.Append("\n").Append(k >= 10 ? Progress.ArmEffects[k - 10] : Progress.Effects[k]);
            }
            sb.Append(rewards.Count == 0 ? "（もう すべて さいだい）" : "\n↑↓ えらぶ").Append(Stage >= 7 ? "　Z で エンディングへ" : "　Z で つぎの面へ");
            body.text = sb.ToString();
        }

        /// <summary>ボス登場の黒帯。0〜1。</summary>
        public void Letterbox(float k)
        {
            float h = Mathf.Round(46 * k);
            barTop.rectTransform.sizeDelta = barBottom.rectTransform.sizeDelta = new Vector2(2000, h * 2);
            barTop.enabled = barBottom.enabled = h > 0;
        }

        /// <summary>ボスの名前の札(黒帯の下に)。</summary>
        public void Card(string name, string sub)
        {
            card.text = name;
            cardSub.text = sub;
            cardTime = 150;
        }

        public void Banner(string text)
        {
            banner.text = text;
            bannerTime = 150;
        }

        public void Tick(SlimeMotor player)
        {
            if (bannerTime > 0) bannerTime--;
            if (cardTime > 0) cardTime--;
            float a = Mathf.Clamp01(cardTime / 30f) * Mathf.Clamp01((150 - cardTime) / 12f);
            card.color = new Color(1f, .9f, .85f, a);
            cardSub.color = new Color(.75f, .8f, 1f, a);
            card.enabled = cardSub.enabled = cardTime > 0;
            // ドーン: 大きく出て、すぐに元の大きさへ
            float slam = 1 + 1.2f * Mathf.Pow(Mathf.Clamp01((cardTime - 138) / 12f), 2);
            card.rectTransform.localScale = Vector3.one * slam;
            talk.enabled = talkText != null && Current == Page.None;
            if (talk.enabled) talk.text = talkText;
        }

        void LateUpdate()
        {
            if (world == null) return;
            bool playing = Current == Page.None;
            banner.enabled = playing && bannerTime > 0;

            string near = null;
            foreach (var (x, text) in signs)
                if (Math.Abs(world.Player.X + 6 - x) < 36) near = text;
            sign.enabled = signBack.enabled = playing && near != null;
            if (near != null) sign.text = near;

            var boss = world.Boss;
            bool fighting = playing && boss != null && boss.Hp > 0;
            fighting &= !barTop.enabled;   // 登場の黒帯の間は体力を出さない
            bossBack.enabled = bossFill.enabled = bossName.enabled = fighting;
            if (!fighting) return;
            bossName.text = world.BossName;
            bossFill.rectTransform.sizeDelta = new Vector2(400f * boss.Hp / boss.MaxHp, 10);
        }

        Image Box(string name, Vector2 at, Vector2 size, Color color)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(transform, false);
            image.rectTransform.anchoredPosition = at;
            image.rectTransform.sizeDelta = size;
            image.color = color;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        Text Label(Vector2 at, int size, Color color)
        {
            var text = new GameObject("label", typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(transform, false);
            text.rectTransform.anchoredPosition = at;
            text.rectTransform.sizeDelta = new Vector2(740, 200);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = color;
            text.raycastTarget = false;
            text.enabled = false;
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Color.black;
            shadow.effectDistance = new Vector2(2, -2);
            return text;
        }
    }
}
