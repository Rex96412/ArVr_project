using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelSurvival
{
    public enum BossStage { Waiting, PlatformSpell, BetweenVisits, Summoning, Pursuit, PlayerLaugh, Retaliation, DoroPursuit, PatrickSummoning, PatrickFight }
    public enum BossCrateTarget { None, Cow, Doro, Patrick }
    public enum PursuitMotion { Hidden, Arriving, Ready, Following, Warning, Attacking, Miss, Falling, Defeat }

    public sealed class BossEncounter
    {
        public const float ShieldRadius = 114f;
        const float Entrance = .85f, ExitStart = 3.16f;
        const float CastOpening = 1.52f, CastWindup = .92f, CastAfterglow = .83f;
        const float LaughStart = GameTuning.BossFirstVisitSeconds - 2.65f;
        const float LaughCue = LaughStart + 3 / 6.5f;
        const float FirstExit = GameTuning.BossFirstVisitSeconds - 1.06f;
        const float SummonSnapStart = 1.40f, RetaliationSnapStart = 2.20f, SnapFrameSeconds = .17f;
        const float PoundStart = 1.02f, PoundFrameSeconds = .185f;
        const float RetaliationExit = 3.35f;
        static readonly PlatformKind[] SpellKinds = { PlatformKind.Bounce, PlatformKind.Grow, PlatformKind.Crumble };
        readonly System.Random random;
        readonly List<Platform> marked = new List<Platform>(3);
        readonly Action<SoundCue> play;
        readonly Action<Vector2, int> burst;
        readonly Action<int> awardPoints;
        int miniBossesStarted;
        bool patrickStarted, patrickDefeated;
        public int PatrickBonus { get; private set; }
        bool PatrickIsNext => !patrickStarted && GameTuning.PatrickScore < NextMiniBossScore;
        public int NextMiniBossScore => miniBossesStarted == 0
            ? GameTuning.BossSummonScore
            : GameTuning.DoroScore + (miniBossesStarted - 1) * GameTuning.MiniBossInterval;
        public bool HoldsBackBeams => Stage is BossStage.Summoning or BossStage.Pursuit or BossStage.PlayerLaugh or BossStage.DoroPursuit
            or BossStage.PatrickSummoning or BossStage.PatrickFight ||
            (Stage == BossStage.Retaliation && VisitTime < RetaliationSnapStart + 3 * SnapFrameSeconds);
        public BossStage Stage { get; private set; }
        public float VisitTime { get; private set; }
        public Vector2 ShieldCenter => ShipPosition - new Vector2(0, 8);
        Vector2 previousShieldCenter, previousCowCenter, previousDoroCenter;
        bool cowWasTangible, doroWasTangible;
        public float ShieldFlash { get; private set; }
        int waveIndex;
        public int SpellCount { get; private set; }
        public int SpellsCompleted { get; private set; }
        public bool ShowingSpell => Stage == BossStage.PlatformSpell && waveIndex < SpellCount && CastTime >= 0;
        public bool SpellLanded => ShowingSpell && CastTime >= CastWindup;
        public PlatformPursuit Cow { get; }
        public DoroDash Doro { get; }
        public PatrickBoss Patrick { get; }
        public bool PlayerLaughing => Stage == BossStage.PlayerLaugh;
        public float PlayerLaughProgress => Mathf.Clamp01(VisitTime / GameTuning.PlayerLaughSeconds);
        public bool FreezesWorld => PlayerLaughing || (SpellLanded && CastTime < CastWindup + GameTuning.BossCastHitStop);
        public bool ShowShip => Stage is BossStage.PlatformSpell or BossStage.Summoning or BossStage.Retaliation or BossStage.PatrickSummoning;
        public bool ShowBanner => ShowShip || Stage is BossStage.Pursuit or BossStage.DoroPursuit or BossStage.PatrickFight;
        public bool BeamsUnlocked { get; private set; }
        public float SnapFlash => Stage switch {
            BossStage.Summoning or BossStage.PatrickSummoning => ImpactStrength(SummonSnapStart + 3 * SnapFrameSeconds, .32f),
            BossStage.Retaliation => ImpactStrength(RetaliationSnapStart + 3 * SnapFrameSeconds, .32f),
            _ => 0
        };
        public float PoundShake => Stage == BossStage.Retaliation
            ? Mathf.Max(ImpactStrength(PoundStart + 2 * PoundFrameSeconds, .19f),
                ImpactStrength(PoundStart + 4 * PoundFrameSeconds, .19f))
            : 0;
        public IReadOnlyList<Platform> Marked => marked;
        float NextCastAt => Mathf.Lerp(CastOpening, LaughStart - 2.47f, waveIndex / (float)Mathf.Max(1, SpellCount - 1));
        float CastTime => VisitTime - NextCastAt;
        public float SpellProgress => Mathf.InverseLerp(0, CastWindup, CastTime);
        public float SpellBurstProgress => Mathf.InverseLerp(CastWindup, CastWindup + CastAfterglow, CastTime);
        public int ShipRow => Stage switch {
            BossStage.PlatformSpell when VisitTime >= LaughStart => 2,
            BossStage.PlatformSpell when ShowingSpell => 1,
            BossStage.Summoning or BossStage.PatrickSummoning when DuringStrip(SummonSnapStart, SnapFrameSeconds) => 3,
            BossStage.Retaliation when DuringStrip(RetaliationSnapStart, SnapFrameSeconds) => 3,
            BossStage.Retaliation when DuringStrip(PoundStart, PoundFrameSeconds) => 4,
            _ => 0
        };
        public int ShipFrame => ShipRow switch {
            0 => (int)(VisitTime * 6) % 6,
            1 => Mathf.Min(5, (int)(CastTime * 4.4f)),
            2 => Mathf.Min(5, (int)((VisitTime - LaughStart) * 6.5f)),
            3 => Mathf.Min(5, (int)((VisitTime - (Stage == BossStage.Retaliation ? RetaliationSnapStart : SummonSnapStart)) / SnapFrameSeconds)),
            _ => Mathf.Min(5, (int)((VisitTime - PoundStart) / PoundFrameSeconds))
        };
        float EndTime => Stage switch {
            BossStage.PlatformSpell => GameTuning.BossFirstVisitSeconds,
            BossStage.Retaliation => GameTuning.BossRetaliationSeconds,
            _ => GameTuning.BossVisitSeconds
        };
        public Vector2 ShipPosition
        {
            get
            {
                float leave = Stage switch {
                    BossStage.PlatformSpell => FirstExit,
                    BossStage.Retaliation => RetaliationExit,
                    _ => ExitStart
                };
                float x = VisitTime < Entrance ? Mathf.SmoothStep(-90, 356, VisitTime / Entrance)
                    : VisitTime > leave ? Mathf.SmoothStep(356, 815, (VisitTime - leave) / (EndTime - leave)) : 356;
                float shake = Mathf.Round(Mathf.Sin(VisitTime * 94) * 6 * PoundShake);
                float height = Stage == BossStage.PlatformSpell ? 174 : 203;
                return new Vector2(x + shake, height + Mathf.Round(4 * Mathf.Sin(VisitTime * 3.6f)));
            }
        }

        bool DuringStrip(float start, float frameTime) => VisitTime >= start && VisitTime < start + 6 * frameTime;
        bool Reached(float previous, float mark) => previous < mark && VisitTime >= mark;
        float ImpactStrength(float mark, float length) => VisitTime < mark ? 0 : 1 - Mathf.InverseLerp(mark, mark + length, VisitTime);

        public BossEncounter(int seed, Action<SoundCue> play, Action<Vector2, int> burst, Action damage, Action<int> awardPoints)
        {
            random = new System.Random(seed);
            this.play = play;
            this.burst = burst;
            this.awardPoints = awardPoints;
            Cow = new PlatformPursuit(play, burst, damage);
            Doro = new DoroDash(play, burst, damage);
            Patrick = new PatrickBoss(play, burst, damage, () =>
            {
                PatrickBonus = GameTuning.PatrickDefeatPoints;
                awardPoints(PatrickBonus);
            });
        }

        public void CheckScore(int score, Player player)
        {
            if (Stage == BossStage.Waiting)
            {
                if (score >= GameTuning.BossSpellScore) StartOpening();
                return;
            }
            if (Stage != BossStage.BetweenVisits) return;
            int threshold = PatrickIsNext ? GameTuning.PatrickScore : NextMiniBossScore;
            if (score >= threshold) StartNextMiniBoss(player);
        }

        public void AdvanceToNext(Player player, PlatformManager platforms)
        {
            if (Stage == BossStage.Waiting)
            {
                StartOpening();
                return;
            }
            if (Stage == BossStage.PlatformSpell) platforms.UnlockSpecials();
            if (Stage is BossStage.Summoning or BossStage.Pursuit or BossStage.PlayerLaugh or BossStage.Retaliation)
                BeamsUnlocked = true;
            Cow.Hide();
            Doro.Hide();
            Patrick.Hide();
            marked.Clear();
            ShieldFlash = 0;
            StartNextMiniBoss(player);
        }

        void StartOpening()
        {
            Stage = BossStage.PlatformSpell;
            VisitTime = 0;
            SpellCount = random.Next(GameTuning.BossMinSpells, GameTuning.BossMaxSpells + 1);
            SpellsCompleted = waveIndex = 0;
            play(SoundCue.BossEnter);
        }

        void StartNextMiniBoss(Player player)
        {
            VisitTime = 0;
            if (PatrickIsNext)
            {
                patrickStarted = true;
                Stage = BossStage.PatrickSummoning;
                play(SoundCue.BossEnter);
                return;
            }
            bool doroNext = miniBossesStarted % 2 == 1;
            miniBossesStarted++;
            if (doroNext)
            {
                Stage = BossStage.DoroPursuit;
                Doro.Summon(player, random.Next(GameTuning.MinPursuitAttacks, GameTuning.MaxPursuitAttacks + 1));
            }
            else
            {
                Stage = BossStage.Summoning;
                play(SoundCue.BossEnter);
            }
        }

        public float CrateContact(Vector2 from, Vector2 to, float radius, bool preview, out BossCrateTarget target)
        {
            target = BossCrateTarget.None;
            if ((Stage is BossStage.Summoning or BossStage.Pursuit) && Cow.CanBeStunned)
            {
                target = BossCrateTarget.Cow;
                Rect body = Cow.Body;
                Vector2 advance = preview || !cowWasTangible ? Vector2.zero : body.center - previousCowCenter;
                return Collision.SegmentHit(from + advance, to, body, radius);
            }
            if (Stage == BossStage.DoroPursuit && Doro.CanBeStunned)
            {
                target = BossCrateTarget.Doro;
                Rect body = Doro.Body;
                Vector2 advance = preview || !doroWasTangible ? Vector2.zero : body.center - previousDoroCenter;
                return Collision.SegmentHit(from + advance, to, body, radius);
            }
            if (Stage is BossStage.PatrickSummoning or BossStage.PatrickFight)
            {
                target = BossCrateTarget.Patrick;
                return Patrick.CrateContact(from, to, radius, preview);
            }
            return float.PositiveInfinity;
        }

        public void HitWithCrate(BossCrateTarget target)
        {
            switch (target)
            {
                case BossCrateTarget.Cow: Cow.HitWithCrate(); break;
                case BossCrateTarget.Doro: Doro.HitWithCrate(); break;
                case BossCrateTarget.Patrick: Patrick.HitWithCrate(); break;
            }
        }

        public float ShieldContact(Vector2 from, Vector2 to, float crateRadius, bool preview = false)
        {
            if (!ShowShip) return float.PositiveInfinity;
            Vector2 center = ShieldCenter;
            Vector2 offset = from - (preview ? center : previousShieldCenter);
            Vector2 delta = to - center - offset;
            float extent = ShieldRadius + crateRadius;
            float c = offset.sqrMagnitude - extent * extent;
            if (c <= 0) return 0;
            float a = delta.sqrMagnitude;
            float b = Vector2.Dot(offset, delta);
            float discriminant = b * b - a * c;
            if (a < .00001f || b >= 0 || discriminant < 0) return float.PositiveInfinity;
            float entry = (-b - Mathf.Sqrt(discriminant)) / a;
            return entry <= 1 ? entry : float.PositiveInfinity;
        }

        public void ReflectCrate(ThrownCrate box, float fraction, float dt)
        {
            Vector2 center = ShieldCenter;
            Vector2 normal = (box.Position - Vector2.Lerp(previousShieldCenter, center, fraction)).normalized;
            if (normal.sqrMagnitude == 0) normal = -box.Velocity.normalized;
            if (normal.sqrMagnitude == 0) normal = Vector2.down;
            Vector2 shieldVelocity = dt > 0 ? (center - previousShieldCenter) / dt : Vector2.zero;
            float inwardSpeed = Vector2.Dot(box.Velocity - shieldVelocity, normal);
            if (inwardSpeed < 0)
                box.Velocity = Vector2.ClampMagnitude(box.Velocity - normal * (inwardSpeed * 1.68f), 1050);
            box.Position = center + normal * (ShieldRadius + ItemSystem.CrateRadius + .7f);
            box.TiltDirection *= -.45f;
            ShieldFlash = .24f;
        }

        public void Tick(float dt, Player player, PlatformManager platforms)
        {
            previousShieldCenter = ShieldCenter;
            cowWasTangible = Cow.CanBeStunned;
            if (cowWasTangible) previousCowCenter = Cow.Body.center;
            doroWasTangible = Doro.CanBeStunned;
            if (doroWasTangible) previousDoroCenter = Doro.Body.center;
            ShieldFlash = Mathf.Max(0, ShieldFlash - dt);
            if (PlayerLaughing)
            {
                float previousLaugh = VisitTime;
                VisitTime += dt;
                if (Reached(previousLaugh, GameTuning.PlayerLaughSeconds / 3)) play(SoundCue.PlayerLaugh);
                if (VisitTime >= GameTuning.PlayerLaughSeconds)
                {
                    Stage = BossStage.Retaliation;
                    VisitTime = 0;
                    play(SoundCue.BossEnter);
                }
                return;
            }
            if (ShowShip)
            {
                float previous = VisitTime;
                VisitTime += dt;
                switch (Stage)
                {
                    case BossStage.PlatformSpell:
                        UpdateSpells(previous, player, platforms);
                        if (Reached(previous, LaughCue)) play(SoundCue.BossLaugh);
                        break;
                    case BossStage.Summoning:
                        if (Reached(previous, SummonSnapStart + 3 * SnapFrameSeconds))
                        {
                            play(SoundCue.BossSnap);
                            Cow.Summon(player, platforms.Active, random.Next(GameTuning.MinPursuitAttacks, GameTuning.MaxPursuitAttacks + 1));
                        }
                        break;
                    case BossStage.PatrickSummoning:
                        if (Reached(previous, SummonSnapStart + 3 * SnapFrameSeconds)) play(SoundCue.BossSnap);
                        break;
                    case BossStage.Retaliation:
                        if (Reached(previous, PoundStart + 2 * PoundFrameSeconds)) play(SoundCue.BossPound);
                        if (Reached(previous, PoundStart + 4 * PoundFrameSeconds)) play(SoundCue.BossPound);
                        if (Reached(previous, RetaliationSnapStart + 3 * SnapFrameSeconds))
                        {
                            play(SoundCue.BossSnap);
                            BeamsUnlocked = true;
                        }
                        break;
                }
                if (VisitTime >= EndTime)
                {
                    Stage = Stage switch {
                        BossStage.PlatformSpell => BossStage.BetweenVisits,
                        BossStage.Summoning => BossStage.Pursuit,
                        BossStage.PatrickSummoning => BossStage.PatrickFight,
                        _ => BossStage.BetweenVisits
                    };
                    marked.Clear();
                }
            }
            if ((Stage == BossStage.Summoning || Stage == BossStage.Pursuit) && Cow.Tick(dt, player, platforms.Active))
            {
                awardPoints(GameTuning.MiniBossDefeatPoints);
                Stage = BossStage.PlayerLaugh;
                VisitTime = 0;
            }
            if ((Stage == BossStage.PatrickFight || (Stage == BossStage.PatrickSummoning &&
                VisitTime >= SummonSnapStart + 3 * SnapFrameSeconds)) && !patrickDefeated)
            {
                if (Patrick.Visible) patrickDefeated = Patrick.Tick(dt, player, platforms.Active);
                else Patrick.TrySummon(player, platforms.Active);
            }
            if (Stage == BossStage.PatrickFight && patrickDefeated) Stage = BossStage.BetweenVisits;
            if (Stage == BossStage.DoroPursuit && Doro.Tick(dt, player, platforms.Active))
            {
                awardPoints(GameTuning.MiniBossDefeatPoints);
                Stage = BossStage.BetweenVisits;
            }
        }

        void UpdateSpells(float previous, Player player, PlatformManager platforms)
        {
            if (waveIndex >= SpellCount) return;
            float startAt = NextCastAt;
            if (Reached(previous, startAt))
            {
                SelectSpellTargets(player, platforms, 1.25f);
                play(SoundCue.BossCast);
            }
            if (Reached(previous, startAt + CastWindup))
            {
                marked.RemoveAll(p => !CanMark(p, player, .2f));
                if (marked.Count == 0) SelectSpellTargets(player, platforms, .2f);
                for (int i = 0; i < marked.Count; i++)
                {
                    Platform p = marked[i];
                    if (p.Kind == PlatformKind.Relay) p.TintBySpell(waveIndex + 1);
                    else
                    {
                        int style = (i + waveIndex) % SpellKinds.Length;
                        if (p.Kind == SpellKinds[style]) style = (style + 1) % SpellKinds.Length;
                        p.Morph(SpellKinds[style]);
                    }
                    burst(new Vector2(p.X, p.Y), 4);
                }
                if (SpellsCompleted == 0) platforms.UnlockSpecials();
                SpellsCompleted++;
                play(SoundCue.BossSeal);
            }
            if (VisitTime >= startAt + CastWindup + CastAfterglow)
            {
                marked.Clear();
                waveIndex++;
            }
        }

        void SelectSpellTargets(Player player, PlatformManager platforms, float minimumLife)
        {
            marked.Clear();
            foreach (var p in platforms.Active)
            {
                if (p.Kind == PlatformKind.Relay || !CanMark(p, player, minimumLife)) continue;
                marked.Add(p);
                if (marked.Count == SpellKinds.Length) return;
            }
            if (marked.Count > 0) return;

            // Sparse waves can recolor a relay while preserving its footing and movement.
            foreach (var p in platforms.Active)
            {
                if (p.Kind != PlatformKind.Relay || !CanMark(p, player, minimumLife)) continue;
                marked.Add(p);
                return;
            }
            foreach (var p in platforms.Active)
            {
                if (p.Kind != PlatformKind.Relay || p.Gone || p.Remaining < minimumLife || p.Right < 38 || p.Left > 682) continue;
                marked.Add(p);
                return;
            }
        }

        static bool CanMark(Platform p, Player player, float minimumLife)
        {
            if (p.Gone || p.Crumbling || p == player.Ground || p.Remaining < minimumLife || p.X < 68 || p.X > 652)
                return false;
            return player.Ground != null || player.X + Player.HalfWidth <= p.Left ||
                player.X - Player.HalfWidth >= p.Right || p.Y < player.Feet;
        }
    }

    public sealed class PlatformPursuit
    {
        const float Edge = 58;
        readonly Action<SoundCue> play;
        readonly Action<Vector2, int> burst;
        readonly Action damage;
        readonly float halfWidth, height;
        Platform support, landing;
        Vector2 start, destination, airVelocity;
        float age, duration, groundOffset, landingOffset;
        float FootWidth => halfWidth * .58f;
        public Platform Ground => support;
        bool attackHit;
        int pursuitHops;
        public PursuitMotion Motion { get; private set; }
        public Vector2 Feet { get; private set; }
        public int Facing { get; private set; } = 1;
        public int Attacks { get; private set; }
        public int AttackLimit { get; private set; }
        public float Age => age;
        public float Progress => Mathf.Clamp01(age / duration);
        public bool WarningLocked => Motion == PursuitMotion.Warning && duration - age <= GameTuning.CowLockedWarning;
        public Vector2 Marker
        {
            get
            {
                float remaining = Mathf.Max(0, duration - age);
                if (Motion == PursuitMotion.Warning) remaining += GameTuning.CowAttackFlight;
                return LandingAt(remaining);
            }
        }
        public Rect Body => new Rect(Feet.x - halfWidth, Feet.y - height, 2 * halfWidth, height - 3);
        public bool Visible => Motion != PursuitMotion.Hidden;
        public bool CanBeStunned => Visible && Motion != PursuitMotion.Defeat;
        public float StunRemaining { get; private set; }
        public bool FallingIntoVoid => Motion is PursuitMotion.Miss or PursuitMotion.Defeat ||
            (Motion == PursuitMotion.Falling && (Feet.y >= GameTuning.VoidTop || Attacks >= AttackLimit));

        public PlatformPursuit(Action<SoundCue> play, Action<Vector2, int> burst, Action damage,
            float halfWidth = 31, float height = 43)
        {
            this.play = play;
            this.burst = burst;
            this.damage = damage;
            this.halfWidth = halfWidth;
            this.height = height;
        }

        public void Hide()
        {
            support = landing = null;
            StunRemaining = 0;
            Begin(PursuitMotion.Hidden, 1);
        }

        public void Summon(Player player, List<Platform> platforms, int attacks)
        {
            Attacks = pursuitHops = 0;
            StunRemaining = 0;
            landingOffset = 0;
            AttackLimit = attacks;
            float x = Mathf.Clamp(player.X + (player.X < 360 ? 172 : -172), 75, 645);
            var preferred = new Vector2(x, Mathf.Clamp(player.Feet, 310, 550));
            PickLanding(platforms, preferred, 0, 2.8f, 720, false);
            support = landing;
            groundOffset = landingOffset;
            Feet = support == null ? preferred : new Vector2(support.X + groundOffset, support.Y);
            Face(player.X);
            if (support != null) Begin(PursuitMotion.Arriving, .86f);
            else StartFall(Vector2.zero);
            play(SoundCue.BossSeal);
        }

        public void HitWithCrate()
        {
            if (!CanBeStunned) return;
            StunRemaining = GameTuning.MiniBossStunSeconds;
            if (support != null) Begin(PursuitMotion.Ready, .12f);
            else if (Motion != PursuitMotion.Falling) StartFall(Vector2.zero);
            else airVelocity.x = 0;
        }

        public bool Tick(float dt, Player player, List<Platform> platforms)
        {
            if (!Visible) return false;
            if (StunRemaining > 0)
            {
                StunRemaining = Mathf.Max(0, StunRemaining - dt);
                if (Motion is PursuitMotion.Arriving or PursuitMotion.Ready)
                {
                    FollowSurface();
                    return false;
                }
            }
            age += dt;
            switch (Motion)
            {
                case PursuitMotion.Arriving:
                case PursuitMotion.Ready:
                    if (!FollowSurface()) break;
                    Face(player.X);
                    if (age >= duration)
                    {
                        if (Attacks >= AttackLimit) StartMiss();
                        else PlanNextMove(player, platforms);
                    }
                    break;
                case PursuitMotion.Following:
                case PursuitMotion.Attacking:
                case PursuitMotion.Miss:
                    TickJump(dt, player, platforms);
                    break;
                case PursuitMotion.Warning:
                    if (!FollowSurface()) break;
                    if (!WarningLocked) AimAttack(player, platforms);
                    Face(Marker.x);
                    if (age >= duration)
                    {
                        Attacks++;
                        pursuitHops = 0;
                        attackHit = false;
                        start = Feet;
                        support = null;
                        Begin(PursuitMotion.Attacking, GameTuning.CowAttackFlight);
                        play(SoundCue.CowLeap);
                    }
                    break;
                case PursuitMotion.Falling:
                    Vector2 from = Feet;
                    airVelocity.y = Mathf.Min(850, airVelocity.y + GameTuning.Gravity * dt);
                    airVelocity.x = Mathf.MoveTowards(airVelocity.x, 0, 540 * dt);
                    Feet += airVelocity * dt;
                    Feet = new Vector2(Mathf.Clamp(Feet.x, Edge, 720 - Edge), Feet.y);
                    if (TryLand(from, platforms, .16f)) break;
                    if (Feet.y >= 658)
                    {
                        Feet = new Vector2(Feet.x, 658);
                        StunRemaining = 0;
                        Begin(PursuitMotion.Defeat, .66f);
                        burst(Feet - new Vector2(0, 18), 4);
                        play(SoundCue.CowFall);
                    }
                    break;
                case PursuitMotion.Defeat:
                    if (age >= duration)
                    {
                        Begin(PursuitMotion.Hidden, 1);
                        return true;
                    }
                    break;
            }
            return false;
        }

        void PlanNextMove(Player player, List<Platform> platforms)
        {
            Vector2 goal = PredictPlayer(player, .30f);
            bool inRange = Mathf.Abs(goal.x - Feet.x) <= 190 && Mathf.Abs(goal.y - Feet.y) <= 112;
            if ((!inRange || support == null || support.Gone) && pursuitHops < 2 &&
                PickLanding(platforms, goal, GameTuning.CowFollowFlight, .92f, 292, true))
            {
                pursuitHops++;
                start = Feet;
                support = null;
                Face(destination.x);
                Begin(PursuitMotion.Following, GameTuning.CowFollowFlight);
                play(SoundCue.CowLeap);
                return;
            }

            // If already close, or if no pursuit jump closes the gap, warn and lunge instead of hopping in place.
            Begin(PursuitMotion.Warning, GameTuning.CowWarning);
            AimAttack(player, platforms);
            play(SoundCue.CowWarning);
        }

        void AimAttack(Player player, List<Platform> platforms)
        {
            float untilLanding = duration - age + GameTuning.CowAttackFlight;
            Vector2 goal = PredictPlayer(player, Mathf.Min(untilLanding * .46f, .40f));
            float horizontal = goal.x - Feet.x;
            if (Mathf.Abs(horizontal) < 38)
            {
                int direction = Mathf.Abs(player.Vx) >= 32 ? (player.Vx > 0 ? 1 : -1)
                    : Mathf.Abs(horizontal) > 3 ? (horizontal > 0 ? 1 : -1) : Facing;
                if (Feet.x + direction * 58 < Edge || Feet.x + direction * 58 > 720 - Edge)
                    direction = -direction;
                goal.x = Mathf.Clamp(Feet.x + direction * 58, Edge, 720 - Edge);
            }

            if (PickLanding(platforms, goal, untilLanding, untilLanding + .15f, 280, false)) return;

            // The launch platform can still be a valid short-hop target.
            landing = support;
            float center = PlatformCenter(support, untilLanding);
            landingOffset = Mathf.Clamp(goal.x - center, -support.Width * .32f, support.Width * .32f);
            destination = new Vector2(Mathf.Clamp(center + landingOffset, Edge, 720 - Edge), support.Y);
        }

        static Vector2 PredictPlayer(Player player, float lead)
        {
            float x = Mathf.Clamp(player.X + player.Vx * lead, Edge, 720 - Edge);
            float y = player.Ground?.Y ?? Mathf.Clamp(player.Feet + player.Vy * lead + .5f * GameTuning.Gravity * lead * lead, 270, 578);
            return new Vector2(x, y);
        }

        bool PickLanding(List<Platform> platforms, Vector2 goal, float seconds, float minimumLife, float reach, bool closingGap)
        {
            landing = null;
            float bestScore = float.PositiveInfinity;
            float currentDistance = PursuitDistance(Feet, goal);
            foreach (var p in platforms)
            {
                if (p.Gone || p.Remaining < minimumLife || (p.Kind != PlatformKind.Relay &&
                    p.Kind != PlatformKind.Normal && p.Kind != PlatformKind.Grow && p.Kind != PlatformKind.Swift)) continue;
                if (reach < 720 && (p.Y < Feet.y - 136 || p.Y > Feet.y + 154)) continue;
                float center = PlatformCenter(p, seconds);
                float left = Mathf.Max(Edge, Mathf.Max(center - p.Width * .39f, Feet.x - reach));
                float right = Mathf.Min(720 - Edge, Mathf.Min(center + p.Width * .39f, Feet.x + reach));
                if (left > right) continue;
                var point = new Vector2(Mathf.Clamp(goal.x, left, right), p.Y);
                float score = PursuitDistance(point, goal);
                if (closingGap && (currentDistance - score < 28 || Vector2.Distance(point, Feet) < 42)) continue;
                if (closingGap && p == support) score += 18;
                if (score >= bestScore) continue;
                bestScore = score;
                landing = p;
                landingOffset = point.x - center;
                destination = point;
            }
            return landing != null;
        }

        static float PursuitDistance(Vector2 point, Vector2 goal) =>
            Mathf.Abs(goal.x - point.x) + Mathf.Abs(goal.y - point.y) * 1.18f;

        static float PlatformCenter(Platform p, float seconds) => p.Kind == PlatformKind.Relay && p.Anchored
            ? Mathf.MoveTowards(p.X, p.Destination, p.Speed * seconds) : p.X + p.Direction * p.Speed * seconds;

        Vector2 LandingAt(float seconds) => landing == null || landing.Gone ? destination
            : new Vector2(Mathf.Clamp(PlatformCenter(landing, seconds) + landingOffset, Edge, 720 - Edge), landing.Y);

        void TickJump(float dt, Player player, List<Platform> platforms)
        {
            Vector2 from = Feet;
            bool attacking = Motion == PursuitMotion.Attacking;
            Vector2 end = Motion == PursuitMotion.Miss ? destination : Marker;
            float t = Progress;
            float arc = attacking ? GameTuning.CowAttackArc : 80;
            Feet = Vector2.Lerp(start, end, t) - new Vector2(0, 4 * arc * t * (1 - t));
            Vector2 jumpVelocity = (Feet - from) / dt;
            airVelocity = jumpVelocity;
            bool landed = TryLand(from, platforms, attacking ? .24f : .09f);
            if (attacking && !attackHit && t > .16f && Body.Overlaps(player.Bounds))
            {
                attackHit = true;
                damage();
            }
            if (!landed && age >= duration) StartFall(jumpVelocity);
        }

        bool TryLand(Vector2 from, List<Platform> platforms, float recovery)
        {
            Platform hit = Collision.FirstTopSurface(from, Feet, FootWidth, platforms, out float first);
            if (hit == null) return false;
            float impactX = Mathf.Lerp(from.x, Feet.x, first);
            float platformX = Mathf.Lerp(hit.PreviousX, hit.X, first);
            groundOffset = Mathf.Clamp(impactX - platformX, -(hit.Width / 2 + FootWidth - 1), hit.Width / 2 + FootWidth - 1);
            Feet = new Vector2(Mathf.Clamp(hit.X + groundOffset, Edge, 720 - Edge), hit.Y);
            hit.Trigger();
            if (hit.Kind == PlatformKind.Bounce && StunRemaining <= 0)
            {
                StartFall(new Vector2(airVelocity.x * .4f, -GameTuning.BounceSpeed * .74f));
                return true;
            }
            support = hit;
            Begin(PursuitMotion.Ready, recovery);
            play(SoundCue.Land);
            return true;
        }

        bool FollowSurface()
        {
            if (support != null && !support.Gone)
            {
                float x = Mathf.Clamp(support.X + groundOffset, Edge, 720 - Edge);
                if (x + FootWidth > support.Left && x - FootWidth < support.Right)
                {
                    Feet = new Vector2(x, support.Y);
                    return true;
                }
            }
            StartFall(Vector2.zero);
            return false;
        }

        void StartFall(Vector2 velocity)
        {
            support = null;
            landing = null;
            airVelocity = velocity;
            Begin(PursuitMotion.Falling, 1);
        }

        void StartMiss()
        {
            start = Feet;
            support = null;
            Face(Feet.x < 360 ? 35 : 685);
            destination = new Vector2(Facing < 0 ? Edge : 720 - Edge, Mathf.Max(Feet.y + 28, 525));
            Begin(PursuitMotion.Miss, .72f);
            play(SoundCue.CowLeap);
        }

        void Face(float x)
        {
            if (Mathf.Abs(x - Feet.x) > 3) Facing = x >= Feet.x ? 1 : -1;
        }

        void Begin(PursuitMotion motion, float seconds)
        {
            Motion = motion;
            age = 0;
            duration = seconds;
        }
    }
}
