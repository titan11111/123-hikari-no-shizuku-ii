using System;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>
    /// スライムの強化と銀貨。面をまたいで残り、PlayerPrefsに保存する。
    /// 強化: 0=体力 1=舌の力 2=魔力 3=守り(各5段階)。アイテム: 1〜6面に1つずつ(ビット)。
    /// </summary>
    public static class Progress
    {
        public const int Kinds = 4, MaxLevel = 5;
        public static readonly string[] Names = { "体力", "舌の力", "魔力", "守り" };
        public static readonly string[] Effects = { "最大HP +20", "攻撃 +15%", "ゲージ +20%", "ダメージ -8%" };
        static readonly int[] Prices = { 60, 120, 200, 300, 450 };
        // 隠された遺物: 1〜6面に1つずつ(HTML版のレリックを元に)。面のどこかの「雫」に紛れていて、近づくまで見えない。
        public static readonly string[] ItemNames = { "鉄仮面の心臓", "蒼い聖杯", "業火の竪琴", "白い薔薇の花びら", "翡翠の歯車", "黒鐘の舌輪" };
        public static readonly string[] ItemEffects = { "最大HP +20", "技ゲージの たまり +20%", "最大HP +20", "最大HP +30", "技ゲージの たまり +20%", "舌の力 +15%" };

        // ---- 武器(HTML版 W01〜W05)。自動で撃つ。Lv0=未所持。W01ははじめから。 ----
        public const int Arms = 5;
        public static readonly string[] ArmNames = { "魔導ピアス", "浮遊鉄球", "銀色のパチンコ球", "異界のバズーカ", "天空レーザー" };
        public static readonly string[] ArmEffects =
        {
            "光の弾を 近くの敵へ(Lv2で2発・Lv3で追尾・Lv4で4発)",
            "まわりを 鉄球が まわる(数と大きさが ふえる)",
            "壁で はねる散弾(3→5→8発)",
            "爆発する弾(Lv が上がると 範囲と威力)",
            "空から 光の柱(Lv5で3本)"
        };
        static readonly int[] ArmPrices = { 0, 40, 80, 140, 220 };
        static readonly int[] arms = { -1, -1, -1, -1, -1 };

        public static int Arm(int id)
        {
            if (arms[id] < 0) arms[id] = PlayerPrefs.GetInt("sv_w" + id, id == 0 ? 1 : 0);
            return arms[id];
        }

        public static void RaiseArm(int id)
        {
            if (Arm(id) >= MaxLevel) return;
            arms[id]++;
            PlayerPrefs.SetInt("sv_w" + id, arms[id]);
            PlayerPrefs.Save();
        }

        public static int ArmPrice(int id) => Arm(id) <= 0 || Arm(id) >= MaxLevel ? 0 : ArmPrices[Arm(id)];

        public static bool BuyArm(int id)
        {
            if (Arm(id) <= 0 || Arm(id) >= MaxLevel || Silver < ArmPrice(id)) return false;
            Silver -= ArmPrice(id);
            RaiseArm(id);
            return true;
        }

        static int silver = -1, items = -1;
        static readonly int[] levels = { -1, -1, -1, -1 };

        public static int Silver
        {
            get { if (silver < 0) silver = PlayerPrefs.GetInt("sv_silver", 0); return silver; }
            set { silver = Math.Max(0, value); PlayerPrefs.SetInt("sv_silver", silver); }
        }

        public static int Level(int kind)
        {
            if (levels[kind] < 0) levels[kind] = PlayerPrefs.GetInt("sv_up" + kind, 0);
            return levels[kind];
        }

        public static int Price(int kind) => Level(kind) >= MaxLevel ? 0 : Prices[Level(kind)];

        public static void Raise(int kind)
        {
            if (Level(kind) >= MaxLevel) return;
            levels[kind]++;
            PlayerPrefs.SetInt("sv_up" + kind, levels[kind]);
            PlayerPrefs.Save();
        }

        public static bool Buy(int kind)
        {
            if (Level(kind) >= MaxLevel || Silver < Price(kind)) return false;
            Silver -= Price(kind);
            Raise(kind);
            return true;
        }

        public static bool HasItem(int id)
        {
            if (items < 0) items = PlayerPrefs.GetInt("sv_items", 0);
            return (items >> id & 1) == 1;
        }

        public static void GiveItem(int id)
        {
            HasItem(id);
            items |= 1 << id;
            PlayerPrefs.SetInt("sv_items", items);
            PlayerPrefs.Save();
        }

        /// <summary>はじめから: 強化・銀貨・アイテムを消す。</summary>
        public static void Reset()
        {
            Silver = 0;
            for (int i = 0; i < Kinds; i++) { levels[i] = 0; PlayerPrefs.SetInt("sv_up" + i, 0); }
            items = 0;
            PlayerPrefs.SetInt("sv_items", 0);
            for (int i = 0; i < Arms; i++) { arms[i] = i == 0 ? 1 : 0; PlayerPrefs.SetInt("sv_w" + i, arms[i]); }
            PlayerPrefs.Save();
        }

        public static int MaxHp => 100 + Level(0) * 20 + (HasItem(0) ? 20 : 0) + (HasItem(2) ? 20 : 0) + (HasItem(3) ? 30 : 0);
        public static double AttackRate => 1 + Level(1) * .15 + (HasItem(5) ? .15 : 0);
        public static double MagicRate => 1 + Level(2) * .2 + (HasItem(1) ? .2 : 0) + (HasItem(4) ? .2 : 0);
        public static double GuardRate => 1 - Level(3) * .08;
    }
}
