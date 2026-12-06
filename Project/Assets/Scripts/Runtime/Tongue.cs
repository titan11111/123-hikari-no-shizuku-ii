using System;

namespace SlimeVania
{
    // ぱくっ(HTML版 tryB / tongueUpdate / absorbEnemy)。小さい敵は飲み込んでHP回復。
    // のっとり・せんのうは次の段階。

    public enum Strike { Lick, Hit, Kill, Absorb, Hurt }

    public sealed partial class StageWorld
    {
        /// <summary>手ごたえの演出用。種類、位置(HTML座標)、数値、向き。</summary>
        public event Action<Strike, double, double, int, int> Struck;

        public int TongueTime { get; private set; }
        public int TongueDir { get; private set; }
        public double TongueLength => TongueTime == 0 ? 0 : Math.Min(TongueTime * 4, LickReach);
        int attackCooldown, windUp;
        /// <summary>舌を出す直前から、引っこめるまで口が開く。</summary>
        public bool MouthOpen => windUp > 0 || TongueTime > 0;
        /// <summary>敵をつかんで口へ引き寄せている。</summary>
        public bool Gulping => caught != null;
        Enemy caught;

        void Emit(Strike kind, double x, double y, int amount, int dir) => Struck?.Invoke(kind, x, y, amount, dir);

        void UpdateTongue(bool pressed)
        {
            var p = Player;
            if (attackCooldown > 0) attackCooldown--;
            if (pressed && attackCooldown == 0 && !p.Seeping && !p.InMachine)
            {
                if (TryPossess()) { attackCooldown = 20; return; }
                attackCooldown = withEnemies ? StartLick() : 22;
                windUp = withEnemies && comboCount > 1 ? 1 : 4;
                TongueDir = p.Dir;
                p.Squash(.78, 1.18);
                Emit(Strike.Lick, p.X + p.W / 2, p.Y + p.H * .55, 0, p.Dir);
            }
            if (windUp > 0 && --windUp == 0 && !p.Seeping && !p.InMachine)
            {
                TongueTime = 1;
                p.Squash(1.3, .76);
            }
            else if (TongueTime > 0) TongueTime++;
            if (TongueTime == 0) return;

            double x0 = p.X + p.W / 2, y0 = p.Y + p.H * .55, length = TongueLength;
            double left = TongueDir > 0 ? x0 : x0 - length;
            if (caught == null)
            {
                foreach (var e in Enemies)
                {
                    bool small = e.Kind == EnemyKind.Rat || e.Kind == EnemyKind.Bat || e.Kind == EnemyKind.Ghost || e.Kind == EnemyKind.VBat || e.Kind == EnemyKind.Moth;
                    if (e.Dead || !small || !e.Hurtable || !(left < e.X + e.W && left + length > e.X
                        && y0 - 6 < e.Y + e.H && y0 + 6 > e.Y)) continue;
                    caught = e;
                    e.Caught = true;
                    break;
                }
            }
            // 大きい敵とボスには舌で打撃(1回の伸びで1度)。
            if (caught == null) LickStrike(left, length, y0);
            if (caught != null)
            {
                caught.X += (x0 - caught.W / 2 - caught.X) * .3;
                caught.Y += (y0 - caught.H / 2 - caught.Y) * .3;
                if (Math.Abs(caught.X + caught.W / 2 - x0) >= 6) return;
                caught.Dead = true;
                caught.Hp = 0;
                if (caught.Kind != EnemyKind.Ghost) p.Heal(8);
                Silver += 2;
                p.Squash(1.35, .75);
                Emit(Strike.Absorb, x0, y0, caught.Kind == EnemyKind.Ghost ? 0 : 8, TongueDir);
                caught = null;
                TongueTime = 0;
            }
            else if (TongueTime > 14) TongueTime = 0;
        }
    }
}
