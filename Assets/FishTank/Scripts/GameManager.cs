using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FishTank
{
    public enum GameState { Ready, Playing, GameOver, Won }

    /// <summary>
    /// Game rules: who eats whom, score, growth and levels, lives, missions, power-ups, the feeding
    /// frenzy, win / lose and restart.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        const string BestScoreKey = "FishTank.BestScore";

        static readonly string[] LevelNames = { "MINNOW", "SWIMMER", "HUNTER", "BRUISER", "APEX" };

        public FishDatabase database;
        public CameraRig cameraRig;

        [Header("Rules")]
        public float startSize = 0.8f;
        public float winSize = 8f;
        [Tooltip("A fish must be this many times longer than another to eat it.")]
        public float eatMargin = 1.15f;
        [Tooltip("Player growth per unit of prey size eaten.")]
        public float growthPerPreySize = 0.07f;
        [Tooltip("Seconds you have to eat the next fish to keep the combo going.")]
        public float comboWindow = 2.5f;
        public int maxCombo = 8;
        public int startLives = 3;
        [Tooltip("Missions can win lives back, but never more than this.")]
        public int maxLives = 3;
        public float respawnDelay = 1.2f;
        public float respawnInvulnerability = 2.5f;
        [Tooltip("Fraction of the player's size lost every time it is eaten.")]
        [Range(0f, 0.5f)] public float deathShrink = 0.25f;
        [Tooltip("Fraction of the frenzy bar lost every time the player is eaten.")]
        [Range(0f, 1f)] public float deathFrenzyLoss = 0.5f;

        [Header("Levels")]
        [Tooltip("Sizes at which the player levels up, smallest first (up to four).")]
        public float[] levelSizes = { 1.5f, 2.5f, 4f, 6f };
        public int levelUpPoints = 250;
        [Tooltip("How much of the frenzy bar a level-up fills.")]
        public float levelUpFrenzy = 0.3f;

        [Header("Feeding frenzy")]
        [Tooltip("Seconds a frenzy lasts: the player can eat anything and nothing can eat the player.")]
        public float frenzySeconds = 6f;
        [Tooltip("How much of the frenzy bar every fish eaten fills.")]
        public float frenzyPerMeal = 0.03f;
        [Tooltip("Extra fill per step of the combo multiplier, so chains fill the bar far faster.")]
        public float frenzyPerCombo = 0.02f;
        public int frenzyScoreMultiplier = 2;

        [Header("Predators")]
        [Tooltip("Seconds after the game starts before any predator may lunge.")]
        public float lungeGrace = 6f;
        [Tooltip("Least time between two predators starting a lunge, so they never gang up.")]
        public float lungeGap = 2.2f;
        public int dodgePoints = 25;

        [Header("Species")]
        [Tooltip("Fraction of the player's size lost by eating a poisonous fish.")]
        [Range(0f, 0.5f)] public float poisonShrink = 0.08f;
        public float poisonSlowSeconds = 2f;
        [Tooltip("Catching a puffer off guard is worth this many times the usual score.")]
        public int pufferBonus = 3;

        [Header("Power-ups (from chests and missions)")]
        [Tooltip("Seconds small fish are pulled towards the player.")]
        public float magnetSeconds = 12f;
        [Tooltip("Seconds of unlimited boost.")]
        public float rushSeconds = 10f;

        [Header("Missions")]
        [Tooltip("An extra life for every this many missions finished.")]
        public int missionsPerLife = 5;

        [Header("Exploring")]
        [Tooltip("Score for swimming into a zone for the first time.")]
        public int discoveryPoints = 100;

        public GameState State { get; private set; } = GameState.Ready;
        public Fish Player { get; private set; }
        public int Score { get; private set; }
        public int Lives { get; private set; }
        public bool Paused { get; private set; }
        public bool PlayerInvulnerable => Time.time < invulnerableUntil;
        public float PlayerMaxSpeed => playerControl != null ? playerControl.MaxSpeed : 5f;
        public bool PlayerDashing => playerControl != null && playerControl.IsBoosting;

        /// <summary>Time.time at which the current game left the title screen.</summary>
        public float StartedAt { get; private set; }
        /// <summary>Score multiplier from eating fish in quick succession (1 = no combo).</summary>
        public int ComboMultiplier => Time.time < comboExpiresAt ? Mathf.Min(comboCount, maxCombo) : 1;
        /// <summary>Feeding frenzy: the player eats everything and cannot be eaten.</summary>
        public bool Frenzy => State == GameState.Playing && Time.time < frenzyUntil;
        /// <summary>Power-up: fish the player can eat are pulled in.</summary>
        public bool Magnet => State == GameState.Playing && Time.time < magnetUntil;
        /// <summary>Power-up: the boost bar does not drain.</summary>
        public bool Rush => State == GameState.Playing && Time.time < rushUntil;
        public bool UnlimitedBoost => Frenzy || Rush;
        /// <summary>Highest level reached so far, 0 = the first.</summary>
        public int Level { get; private set; }

        static bool skipTitleOnce;

        PlayerFish playerControl;
        Hud hud;
        Juice juice;
        Missions missions;
        int comboCount;
        float comboExpiresAt;
        float invulnerableUntil;
        float restartAllowedAt;
        bool[] discovered;
        int treasuresFound;
        int treasuresTotal;
        float frenzyMeter;
        float frenzyUntil;
        bool frenzyRunning;
        float nextLungeAllowedAt;
        float nextSpikeAt;
        bool shield;
        float magnetUntil;
        float rushUntil;
        SpriteRenderer shieldBubble;
        int bestScore;
        string shownPowerUps;

        static readonly Color PoisonColor = new Color(0.8f, 0.4f, 1f);
        static readonly Color SpikeColor = new Color(1f, 0.9f, 0.3f);
        static readonly Color DangerColor = new Color(1f, 0.25f, 0.2f);
        static readonly Color GoldColor = new Color(1f, 0.85f, 0.25f);
        static readonly Color ShieldColor = new Color(0.4f, 0.95f, 1f);

        void Awake()
        {
            Instance = this;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            hud = Hud.Create();
            juice = Juice.Create();
            Lives = startLives;
            bestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
            hud.SetBest(bestScore);

            if (database == null || database.playerPrefab == null)
            {
                hud.SetMessage("No fish found.\nRun FishTank > Build Game from the Unity menu.");
                enabled = false;
                return;
            }

            discovered = new bool[World.ZoneNames.Length];
            treasuresTotal = Treasure.All.Count;

            // Start just above the sea bed, among the rocks and weeds.
            Player = Instantiate(database.playerPrefab, new Vector3(0f, World.Floor(0f) + 7f, 0f), Quaternion.identity);
            Player.name = "Player";
            Player.destroyWhenEaten = false;
            Player.SetSize(startSize, true);
            Player.Face(Vector3.right, true);
            playerControl = Player.gameObject.AddComponent<PlayerFish>();

            Level = LevelAt(startSize);
            missions = new Missions(MissionAvailable, OnMissionCompleted);

            // Marks on the growth bar where the next levels are.
            var ticks = new float[levelSizes.Length];
            for (int i = 0; i < ticks.Length; i++) ticks[i] = Mathf.InverseLerp(startSize, winSize, levelSizes[i]);
            hud.SetLevelTicks(ticks);

            hud.SetMessage(null);
            hud.SetMissions(missions);
            RefreshHud();

            // "Play again" after a game over goes straight back into the action.
            if (skipTitleOnce)
            {
                skipTitleOnce = false;
                BeginGame();
            }
            else
            {
                hud.ShowTitle(true);
            }
        }

        void BeginGame()
        {
            State = GameState.Playing;
            StartedAt = Time.time;
            hud.ShowTitle(false);
        }

        // ---------------------------------------------------------------- levels

        int LevelAt(float size)
        {
            int level = 0;
            foreach (float s in levelSizes)
                if (size >= s) level++;
            return Mathf.Min(level, LevelNames.Length - 1);
        }

        static string LevelName(int level) => LevelNames[Mathf.Clamp(level, 0, LevelNames.Length - 1)];

        // Growing past a threshold is an event: fanfare, points and a good push on the frenzy bar.
        void CheckLevelUp()
        {
            int now = LevelAt(Player.TargetSize);
            if (now <= Level) return;

            Level = now;
            Score += levelUpPoints * now;
            RefreshHud();

            juice.FrenzyStart();
            juice.Bubbles(Player.Position, 20, Player.Size * 0.2f);
            juice.HitStop(0.08f);
            if (cameraRig != null) cameraRig.Shake(0.6f);
            hud.Banner("LEVEL UP!  +" + levelUpPoints * now, LevelName(now));

            Report(MissionKind.LevelUp);
            if (!Frenzy)
            {
                frenzyMeter += levelUpFrenzy;
                if (frenzyMeter >= 1f) StartFrenzy();
            }
        }

        // ---------------------------------------------------------------- missions

        void Report(MissionKind kind, int amount = 1)
        {
            missions.Report(kind, amount);
            hud.SetMissions(missions);
        }

        bool MissionAvailable(MissionKind kind)
        {
            switch (kind)
            {
                // Puffers only turn up while the player is roughly their size.
                case MissionKind.EatPuffer: return Player.TargetSize > 1.3f && Player.TargetSize < 5f;
                case MissionKind.CollectTreasure: return treasuresTotal - treasuresFound >= 3;
                case MissionKind.LevelUp: return Level < Mathf.Min(levelSizes.Length, LevelNames.Length - 1);
                case MissionKind.DiscoverZones:
                    for (int i = 0; i < discovered.Length; i++)
                        if (!discovered[i] && i != World.HomeZone) return true;
                    return false;
                default: return true;
            }
        }

        void OnMissionCompleted(Mission mission)
        {
            Score += mission.points;
            string reward = GrantPowerUp(mission.reward);

            bool extraLife = missionsPerLife > 0 && missions.Completed % missionsPerLife == 0 && Lives < maxLives;
            if (extraLife) Lives++;
            RefreshHud();

            juice.FrenzyStart();
            juice.Bubbles(Player.Position, 14, Player.Size * 0.18f);
            hud.Popup(Player.Position + Vector3.up * (Player.Size * 1.2f),
                "MISSION DONE  +" + mission.points + "\n" + reward + (extraLife ? "  +1 LIFE" : ""), GoldColor, 1.1f);
        }

        // ---------------------------------------------------------------- power-ups

        /// <summary>Switches a power-up on and returns its name for the HUD.</summary>
        string GrantPowerUp(PowerUp powerUp)
        {
            switch (powerUp)
            {
                case PowerUp.Shield:
                    shield = true;
                    return "SHIELD";
                case PowerUp.Magnet:
                    magnetUntil = Mathf.Max(magnetUntil, Time.time) + magnetSeconds;
                    return "MAGNET";
                default:
                    rushUntil = Mathf.Max(rushUntil, Time.time) + rushSeconds;
                    return "RUSH";
            }
        }

        static string PowerUpHint(PowerUp powerUp)
        {
            switch (powerUp)
            {
                case PowerUp.Shield: return "SHIELD: ONE FREE ESCAPE";
                case PowerUp.Magnet: return "MAGNET: FOOD COMES TO YOU";
                default: return "RUSH: UNLIMITED BOOST";
            }
        }

        // The shield took the bite instead: it pops and the player is thrown clear.
        void BreakShield(Fish eater)
        {
            shield = false;
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + 1.5f);
            nextLungeAllowedAt = Mathf.Max(nextLungeAllowedAt, Time.time + 2.5f);
            playerControl.Knock(Player.Position - eater.Position);

            juice.Sting();
            juice.Bubbles(Player.Position, 18, Player.Size * 0.2f);
            juice.HitStop(0.08f);
            hud.Popup(Player.Position, "SHIELD!", ShieldColor, 1.5f);
            if (cameraRig != null) cameraRig.Shake(0.7f);
        }

        void UpdatePowerUps()
        {
            // A bubble round the player while the shield is up.
            bool show = shield && State == GameState.Playing && Player.IsAlive;
            if (show && shieldBubble == null && Juice.BubbleSprite != null)
            {
                shieldBubble = new GameObject("Shield").AddComponent<SpriteRenderer>();
                shieldBubble.sprite = Juice.BubbleSprite;
            }
            if (shieldBubble != null)
            {
                shieldBubble.enabled = show;
                if (show)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
                    shieldBubble.transform.position = Player.Position + Vector3.back * (Player.Size * 0.7f);
                    shieldBubble.transform.localScale = Vector3.one * (Player.Size * (1.7f + 0.08f * pulse));
                    shieldBubble.color = new Color(ShieldColor.r, ShieldColor.g, ShieldColor.b, 0.55f + 0.25f * pulse);
                }
            }

            string text = string.Empty;
            if (State == GameState.Playing)
            {
                if (shield) text = "SHIELD";
                if (Magnet) text += (text.Length > 0 ? "     " : "") + "MAGNET " + Mathf.CeilToInt(magnetUntil - Time.time) + "s";
                if (Rush) text += (text.Length > 0 ? "     " : "") + "RUSH " + Mathf.CeilToInt(rushUntil - Time.time) + "s";
            }
            if (text != shownPowerUps)
            {
                shownPowerUps = text;
                hud.SetPowerUps(text);
            }
        }

        // ---------------------------------------------------------------- exploring

        // The first time the player swims into a zone it is announced and rewarded.
        void CheckZone()
        {
            if (!Player.IsAlive) return;
            int zone = World.ZoneAt(Player.Position.x, Player.Position.y);
            if (zone < 0 || discovered[zone]) return;

            discovered[zone] = true;
            if (zone == World.HomeZone)
            {
                hud.Banner("WELCOME TO", World.ZoneNames[zone]);
                return;
            }

            Score += discoveryPoints;
            RefreshHud();
            juice.Chomp(maxCombo);
            hud.Banner("DISCOVERED  +" + discoveryPoints, World.ZoneNames[zone]);
            Report(MissionKind.DiscoverZones);
        }

        /// <summary>The player swam into a pearl or a chest.</summary>
        public void Collect(Treasure treasure)
        {
            treasuresFound++;
            Score += treasure.points;

            Vector3 at = treasure.transform.position;
            juice.Chomp(treasure.big ? maxCombo : 5);
            juice.Bubbles(at, treasure.big ? 18 : 6, treasure.big ? 0.3f : 0.15f);
            hud.Popup(at, "+" + treasure.points, GoldColor, treasure.big ? 1.8f : 1.1f);
            if (treasure.big)
            {
                // Every chest holds a power-up, but never a shield: those are only earned by missions.
                var powerUp = Random.value < 0.5f ? PowerUp.Magnet : PowerUp.Rush;
                GrantPowerUp(powerUp);
                hud.Banner("TREASURE CHEST  +" + treasure.points, PowerUpHint(powerUp));
                if (cameraRig != null) cameraRig.Shake(0.4f);
            }
            else
            {
                // A pearl tops the boost bar up a little.
                playerControl.OnAte();
            }

            RefreshHud();
            Report(MissionKind.CollectTreasure);

            if (treasuresTotal > 0 && treasuresFound >= treasuresTotal)
                hud.Banner("EVERY TREASURE FOUND!", "MASTER EXPLORER");
        }

        public void VentBubble(Vector3 position, float size)
        {
            juice.Bubbles(position, 1, size, Vector3.up * (size * 14f));
        }

        public void OnPlayerDashed(Vector3 backwards)
        {
            juice.Whoosh();
            juice.Bubbles(Player.Position + backwards * (Player.Size * 0.4f), 6, Player.Size * 0.1f,
                backwards * (Player.Size * 3f));
        }

        /// <summary>The player leapt out of or dived back into the water; <paramref name="strength"/> ~1 is a normal leap.</summary>
        public void OnPlayerSplash(Vector3 at, float strength)
        {
            strength = Mathf.Clamp(strength, 0.5f, 2.5f);
            juice.Whoosh();
            float size = Player.Size;
            // Spray just under the surface, thrown out to both sides.
            for (int side = -1; side <= 1; side += 2)
                juice.Bubbles(at + new Vector3(side * size * 0.3f, -0.3f * size, 0f), Mathf.RoundToInt(5 * strength),
                    size * 0.12f, new Vector3(side * size * 4f * strength, -size, 0f));
            if (cameraRig != null) cameraRig.Shake(0.12f * strength);
        }

        public void OnPlayerDashTrail(Vector3 backwards)
        {
            juice.Bubbles(Player.Position + backwards * (Player.Size * 0.4f), 1, Player.Size * 0.08f);
        }

        // ---------------------------------------------------------------- eating rules

        public bool CanEat(Fish eater, Fish prey)
        {
            // In a frenzy the player eats anything, spikes and all, and nothing eats the player.
            if (Frenzy)
            {
                if (eater == Player) return true;
                if (prey == Player) return false;
            }

            if (prey.Spiky) return false;
            return eater.Size >= prey.Size * eatMargin;
        }

        /// <summary>
        /// A predator asks before it winds up to lunge. Only one may go at a time, and never right
        /// at the start of a game. Saying yes also sounds the warning.
        /// </summary>
        public bool TryStartLunge(Fish predator)
        {
            if (State != GameState.Playing || Time.time < nextLungeAllowedAt || Time.time < StartedAt + lungeGrace)
                return false;

            nextLungeAllowedAt = Time.time + lungeGap;
            juice.Warn();
            hud.Popup(predator.Position + Vector3.up * (predator.Size * 0.6f), "!", DangerColor, 2f);
            return true;
        }

        public void OnPredatorLunged(Fish predator, Vector3 direction)
        {
            juice.Whoosh();
            juice.Bubbles(predator.Position - direction * (predator.Size * 0.4f), 8, predator.Size * 0.1f,
                -direction * (predator.Size * 3f));
        }

        /// <summary>A lunge ran its course without catching the player.</summary>
        public void OnLungeMissed(Fish predator)
        {
            if (State != GameState.Playing || !Player.IsAlive || Frenzy || PlayerInvulnerable) return;

            Score += dodgePoints;
            RefreshHud();
            hud.Popup(Player.Position + Vector3.up * Player.Size, "DODGED!  +" + dodgePoints, Color.white, 1f);
            Report(MissionKind.DodgeLunges);
        }

        void StartFrenzy()
        {
            frenzyMeter = 0f;
            frenzyUntil = Time.time + frenzySeconds;
            frenzyRunning = true;
            juice.FrenzyStart();
            juice.Bubbles(Player.Position, 24, Player.Size * 0.2f);
            hud.Banner("EAT EVERYTHING!", "FEEDING FRENZY");
            if (cameraRig != null) cameraRig.Shake(0.6f);
            Report(MissionKind.StartFrenzy);
        }

        void EndFrenzy()
        {
            frenzyRunning = false;
            // A moment to get clear of whatever was being chased a second ago.
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + 1.5f);
            nextLungeAllowedAt = Mathf.Max(nextLungeAllowedAt, Time.time + 2.5f);
        }

        // Swimming into a blown-up puffer: thrown back off the spikes, and the combo is gone.
        void CheckSpikes()
        {
            if (!Player.IsAlive || Frenzy || Time.time < nextSpikeAt) return;

            var all = Fish.All;
            for (int i = 0; i < all.Count; i++)
            {
                Fish f = all[i];
                if (f == Player || !f.IsAlive || !f.Spiky) continue;

                Vector3 away = Player.Position - f.Position;
                float reach = Player.Radius + f.Radius;
                if (away.sqrMagnitude > reach * reach) continue;

                nextSpikeAt = Time.time + 0.5f;
                comboCount = 0;
                comboExpiresAt = 0f;
                frenzyMeter = Mathf.Max(0f, frenzyMeter - 0.1f);
                playerControl.Knock(away);

                juice.Sting();
                juice.Bubbles(Player.Position, 6, Player.Size * 0.12f);
                hud.Popup(f.Position, "SPIKY!", SpikeColor, 1.2f);
                if (cameraRig != null) cameraRig.Shake(0.5f);
                return;
            }
        }

        // Lionfish: no growth, no points. The player shrinks a little and is sluggish for a while.
        void OnPlayerPoisoned(Fish prey)
        {
            comboCount = 0;
            comboExpiresAt = 0f;
            frenzyMeter = Mathf.Max(0f, frenzyMeter - 0.1f);
            Player.SetSize(Mathf.Max(startSize, Player.TargetSize * (1f - poisonShrink)));
            playerControl.Slow(poisonSlowSeconds);
            RefreshHud();

            juice.Sting();
            juice.Bubbles(prey.Position, 8, Player.Size * 0.12f);
            juice.HitStop(0.06f);
            hud.Popup(prey.Position, "POISON!", PoisonColor, 1.4f);
            if (cameraRig != null) cameraRig.Shake(0.6f);
        }

        // ---------------------------------------------------------------- main loop

        void SetPaused(bool paused)
        {
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            hud.ShowPanel(paused, missions,
                "LEVEL " + (Level + 1) + "  " + LevelName(Level) + "        SCORE " + Score + "        BEST " +
                Mathf.Max(bestScore, Score));
        }

        void Update()
        {
            // Tab opens the missions panel and freezes the tank behind it.
            if (State == GameState.Playing && hud.MenuPressed()) SetPaused(!Paused);
            if (Paused)
            {
                if (State == GameState.Playing) return;
                SetPaused(false);
            }

            switch (State)
            {
                case GameState.Ready:
                    if (hud.NewGamePressed()) BeginGame();
                    break;

                case GameState.Playing:
                    if (Player.IsAlive)
                        Player.SetVisible(!PlayerInvulnerable || Mathf.FloorToInt(Time.time * 10f) % 2 == 0);
                    CheckZone();
                    CheckSpikes();
                    if (frenzyRunning && !Frenzy) EndFrenzy();
                    break;

                case GameState.GameOver:
                case GameState.Won:
                    if (Time.unscaledTime >= restartAllowedAt && AnyPress())
                    {
                        skipTitleOnce = true;
                        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                    }
                    break;
            }

            bool playing = State == GameState.Playing;
            hud.SetCombo(playing ? ComboMultiplier : 1, Mathf.Clamp01((comboExpiresAt - Time.time) / comboWindow));
            hud.SetDash(playerControl.Boost01);
            hud.SetFrenzy(Frenzy ? (frenzyUntil - Time.time) / frenzySeconds : frenzyMeter, Frenzy);
            UpdatePowerUps();

            ResolveEating();
        }

        void ResolveEating()
        {
            var all = Fish.All;
            for (int i = 0; i < all.Count; i++)
            {
                Fish eater = all[i];
                if (!eater.IsAlive) continue;
                if (eater == Player && State != GameState.Playing) continue;

                for (int j = 0; j < all.Count; j++)
                {
                    Fish prey = all[j];
                    if (i == j || !prey.IsAlive || !CanEat(eater, prey)) continue;
                    if (prey == Player && (State != GameState.Playing || PlayerInvulnerable)) continue;

                    // The player gets a more generous bite than the other fish.
                    float reach = prey.Radius + eater.Size * (eater == Player ? 0.35f : 0.15f);
                    if ((eater.MouthPosition - prey.Position).sqrMagnitude > reach * reach) continue;

                    eater.Bite();
                    if (prey == Player && shield)
                    {
                        BreakShield(eater);
                        continue;
                    }

                    // Whether this was a fish the player could not normally eat (only possible in a frenzy).
                    bool giant = eater == Player && eater.Size < prey.Size * eatMargin;
                    prey.GetEaten(eater);

                    if (eater == Player) OnPlayerAte(prey, giant);
                    else if (prey == Player) OnPlayerEaten();
                }
            }
        }

        void OnPlayerAte(Fish prey, bool giant)
        {
            bool frenzy = Frenzy;
            if (prey.Trait == FishTrait.Poison && !frenzy)
            {
                OnPlayerPoisoned(prey);
                return;
            }

            comboCount = Time.time < comboExpiresAt ? comboCount + 1 : 1;
            comboExpiresAt = Time.time + comboWindow;
            int multiplier = Mathf.Min(comboCount, maxCombo);
            int points = Mathf.Max(1, Mathf.RoundToInt(prey.Size * 10f)) * multiplier;
            if (prey.Trait == FishTrait.Puffer) points *= pufferBonus;
            if (frenzy) points *= frenzyScoreMultiplier;

            Score += points;
            playerControl.OnAte();
            // Swallowing a giant in a frenzy is worth a lot, but not a whole stage of growth at once.
            float meal = Mathf.Min(prey.Size, Player.TargetSize * 1.5f);
            Player.SetSize(Player.TargetSize + meal * growthPerPreySize);
            RefreshHud();

            // Feedback scales with how big the mouthful was.
            bool bigBite = prey.Size >= Player.Size * 0.6f;
            float heat = Mathf.InverseLerp(1f, maxCombo, multiplier);
            juice.Chomp(comboCount);
            juice.Bubbles(prey.Position, bigBite ? 10 : 6, Player.Size * 0.12f);
            hud.Popup(prey.transform.position, "+" + points,
                Color.Lerp(Color.white, new Color(1f, 0.55f, 0.1f), heat), 1f + 0.6f * heat);
            if (cameraRig != null) cameraRig.Shake(bigBite ? 0.45f : 0.22f);
            if (bigBite) juice.HitStop(0.05f);

            if (Player.TargetSize >= winSize)
            {
                FinishGame(GameState.Won, "YOU RULE THE TANK!", "play again");
                return;
            }

            missions.Report(MissionKind.EatFish);
            if (prey.Trait == FishTrait.School) missions.Report(MissionKind.EatSchoolers);
            if (prey.Trait == FishTrait.Puffer) missions.Report(MissionKind.EatPuffer);
            if (giant) missions.Report(MissionKind.FrenzyGiants);
            missions.ReportBest(MissionKind.ReachCombo, multiplier);
            hud.SetMissions(missions);

            if (!frenzy)
            {
                frenzyMeter += frenzyPerMeal + frenzyPerCombo * multiplier;
                if (frenzyMeter >= 1f) StartFrenzy();
            }

            CheckLevelUp();
        }

        void OnPlayerEaten()
        {
            Lives--;
            comboCount = 0;
            comboExpiresAt = 0f;
            magnetUntil = rushUntil = 0f;
            frenzyMeter *= 1f - deathFrenzyLoss;

            // Being eaten costs some of what you have grown, as well as a life.
            if (Lives > 0)
            {
                Player.SetSize(Mathf.Max(startSize, Player.TargetSize * (1f - deathShrink)), true);
                hud.Popup(Player.Position + Vector3.up * Player.Size, Lives == 1 ? "-1 LIFE\nLAST LIFE!" : "-1 LIFE",
                    DangerColor, 1.6f);
            }
            RefreshHud();

            juice.Death();
            juice.Bubbles(Player.Position, 16, Player.Size * 0.15f);
            juice.HitStop(0.12f);
            if (cameraRig != null) cameraRig.Shake(1f);

            if (Lives <= 0) FinishGame(GameState.GameOver, "GAME OVER", "try again");
            else StartCoroutine(Respawn());
        }

        void FinishGame(GameState state, string headline, string again)
        {
            State = state;
            restartAllowedAt = Time.unscaledTime + 1f;

            bool newBest = Score > bestScore;
            if (newBest)
            {
                bestScore = Score;
                PlayerPrefs.SetInt(BestScoreKey, bestScore);
                PlayerPrefs.Save();
            }

            hud.SetMessage(headline + "\n\nScore: " + Score + "\n" +
                           (newBest ? "NEW BEST!" : "Best: " + bestScore) +
                           "\nLevel " + (Level + 1) + "  " + LevelName(Level) +
                           "     Missions: " + missions.Completed +
                           "\n\nPress any key or tap to " + again);
        }

        IEnumerator Respawn()
        {
            yield return new WaitForSeconds(respawnDelay);
            if (State != GameState.Playing) yield break;

            invulnerableUntil = Time.time + respawnInvulnerability;
            nextLungeAllowedAt = Mathf.Max(nextLungeAllowedAt, invulnerableUntil + 1.5f);
            Player.Revive(Player.Position);
        }

        void RefreshHud()
        {
            float size = Player != null ? Player.TargetSize : startSize;
            hud.SetScore(Score);
            hud.SetLives(Lives);
            hud.SetTreasure(treasuresFound, treasuresTotal);
            hud.SetGrowth(Mathf.InverseLerp(startSize, winSize, size));
            hud.SetLevel(Level, LevelName(Level));
        }

        static bool AnyPress()
        {
            var k = Keyboard.current;
            if (k != null && k.anyKey.wasPressedThisFrame) return true;
            var p = Pointer.current;
            if (p != null && p.press.wasPressedThisFrame) return true;
            var g = Gamepad.current;
            return g != null && (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame);
        }
    }
}
