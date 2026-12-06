using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlimeVania
{
    /// <summary>VOICEVOX(春日部つむぎ)の掛け声と、敵・画面の効果音。声と間隔はHTML版に合わせる。</summary>
    public sealed class SlimeSound : MonoBehaviour
    {
        [SerializeField] AudioClip[] voices, effects;

        readonly Dictionary<string, AudioClip> byName = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> next = new Dictionary<string, float>();
        readonly Dictionary<Enemy, EnemyState> states = new Dictionary<Enemy, EnemyState>();
        AudioSource voice, speaker;
        float busyUntil;
        bool pinched, raged;
        BossState lastBoss;

        public void Bind(AudioClip[] voiceClips, AudioClip[] effectClips) => (voices, effects) = (voiceClips, effectClips);

        void Awake()
        {
            voice = gameObject.AddComponent<AudioSource>();
            speaker = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = speaker.playOnAwake = false;
            foreach (var clip in voices) if (clip != null) byName[clip.name] = clip;
            foreach (var clip in effects) if (clip != null) byName[clip.name] = clip;
        }

        public void Effect(string name, float volume = 1)
        {
            if (byName.TryGetValue(name, out var clip)) speaker.PlayOneShot(clip, volume);
        }

        /// <summary>声は重ねない。force は今の声を止めて言う。gap は同じ声を休ませる秒数。</summary>
        public void Voice(string name, float gap = 0, bool force = false)
        {
            if (!byName.TryGetValue("sv_" + name, out var clip)) return;
            float now = Time.unscaledTime;
            if (!force && now < busyUntil) return;
            if (next.TryGetValue(name, out var ready) && now < ready) return;
            next[name] = now + gap;
            busyUntil = now + clip.length;
            voice.Stop();
            voice.clip = clip;
            voice.Play();
        }

        public void OnMotor(SlimeEvent happened)
        {
            if (happened == SlimeEvent.Jump && UnityEngine.Random.value < .35f) Voice("jump", 2.5f);
            else if (happened == SlimeEvent.Float) Voice("float", 4);
            else if (happened == SlimeEvent.Seep) Voice("seep", 4);
        }

        public void OnWorld(WorldEvent happened)
        {
            if (happened == WorldEvent.Check) Voice("check", 0, true);
            else if (happened == WorldEvent.Chest) Voice("chest", 0, true);
            else if (happened == WorldEvent.Split) Voice("split");
            else if (happened == WorldEvent.Merge) Voice("merge");
        }

        public void OnMove(MoveEvent kind)
        {
            switch (kind)
            {
                case MoveEvent.Combo1: case MoveEvent.Combo2: Effect("puni", .6f); break;
                case MoveEvent.Combo3: Effect("hitBig", .8f); break;
                case MoveEvent.Plunge: Effect("scrape", .7f); break;
                case MoveEvent.PlungeLand: Effect("B5_stomp"); break;
                case MoveEvent.Dash: Effect("pierce", .7f); break;
                case MoveEvent.Back: Effect("pop", .6f); break;
                case MoveEvent.Possess: Effect("charm"); Voice("possess", 0, true); break;
                case MoveEvent.Slash: Effect("scythe"); break;
                case MoveEvent.Unpossess: Effect("crumble"); break;
                case MoveEvent.Giant: Effect("gain"); Voice("power", 0, true); break;
                case MoveEvent.GiantStomp: Effect("meteor"); break;
                case MoveEvent.GiantWarn: Effect("metalTick"); break;
                case MoveEvent.GiantEnd: Effect("pop"); break;
            }
        }

        public void Tick(StageWorld world)
        {
            var player = world.Player;
            if (player.Hp > 30) pinched = false;
            else if (!pinched) { pinched = true; Voice("pinch", 0, true); }

            // 敵は、予兆と攻撃に入った瞬間に鳴らす。画面の近くだけ。
            foreach (var enemy in world.Enemies)
            {
                states.TryGetValue(enemy, out var before);
                states[enemy] = enemy.State;
                if (before == enemy.State || enemy.Dead || Math.Abs(enemy.X - player.X) > 220) continue;
                if (enemy.State == EnemyState.Telegraph) Effect("tele", .45f);
                else if (enemy.State == EnemyState.Attack)
                    Effect(enemy.Kind switch
                    {
                        EnemyKind.Rat => "squeak", EnemyKind.Bat => "bat", EnemyKind.Ghost => "ghost",
                        EnemyKind.Knight => "metal", _ => "clang"
                    }, .7f);
            }

            var boss = world.Boss;
            if (boss == null) { raged = false; return; }
            if (world.BossState != lastBoss)
            {
                if (world.BossState == BossState.ChargeWarn) Voice("warn", 5);
                if (world.BossState == BossState.Stun) Voice("chance", 3, true);
                lastBoss = world.BossState;
            }
            if (!raged && boss.Hp > 0 && boss.Hp < boss.MaxHp * .4) { raged = true; Voice("rage", 0, true); }
        }
    }
}
