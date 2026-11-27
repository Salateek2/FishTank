using UnityEngine;

namespace FishTank
{
    /// <summary>
    /// Tank fish: cruises across the screen on the same X/Y plane as the player, flees from a player
    /// that can eat it and hunts a player it can eat.
    ///
    /// Predators do more than follow: when the player is in range they stop, wind up for a moment
    /// (the HUD flashes a warning) and then lunge in a straight line, faster than the player can swim
    /// but slower than a boost. Afterwards they are worn out for a while.
    ///
    /// Species traits (see <see cref="FishTrait"/>):
    ///   Puffer - blows up when the player comes to eat it, and cannot be eaten until it tires
    ///   Poison - knows it is nasty, so it never bothers to run away
    ///   School - followers keep formation round a leader and scatter when chased
    /// </summary>
    [RequireComponent(typeof(Fish))]
    public class AIFish : MonoBehaviour
    {
        enum Mode { Cruise, WindUp, Lunge, Tired }

        // Lunge tuning. The lunge is faster than the player's top speed and slower than a boost.
        const float WindUpSeconds = 0.6f;
        const float LungeSeconds = 0.7f;
        const float TiredSeconds = 1.6f;
        const float LungeSpeedVsPlayer = 1.7f;

        // Puffer tuning.
        const float PuffUpSeconds = 0.3f;
        const float PuffHoldSeconds = 3f;       // how long it can stay blown up before it tires
        const float PuffRecoverSeconds = 2.5f;  // how long a tired puffer needs before it can do it again
        const float PuffCalmSeconds = 1.2f;     // deflates this long after the danger has gone

        public Fish Fish { get; private set; }

        Vector3 heading = Vector3.right;
        float cruiseSpeed = 2f;
        float wanderPhase;
        float wanderFrequency;
        float turnPhase;

        Mode mode;
        float modeUntil;
        float nextLungeAt;
        Vector3 lungeDirection;
        float lungeSpeed;

        bool puffed;
        float puffStamina = 1f;
        float puffCalm;

        AIFish leader;
        Vector3 schoolOffset;

        // How this species lunges; the defaults suit most predators.
        float windUpSeconds = WindUpSeconds;
        float lungeSeconds = LungeSeconds;
        float lungeSpeedVsPlayer = LungeSpeedVsPlayer;
        float lungeRange = 1f;
        SpriteRenderer lure;

        void Awake()
        {
            Fish = GetComponent<Fish>();

            switch (Fish.Trait)
            {
                case FishTrait.Charger:
                    // Swordfish: seen coming from a long way off, but very fast and very far.
                    windUpSeconds = 0.9f;
                    lungeSeconds = 1.1f;
                    lungeSpeedVsPlayer = 1.85f;
                    lungeRange = 1.8f;
                    break;
                case FishTrait.Lure:
                    // Anglerfish: a short snap at whatever has come close to look at the light.
                    windUpSeconds = 0.5f;
                    lungeSeconds = 0.5f;
                    lungeRange = 0.8f;
                    break;
            }
        }

        void OnDestroy()
        {
            if (lure != null) Destroy(lure.gameObject);
        }

        // The anglerfish's light: a glowing gold orb hanging in front of its mouth, about the size
        // and colour of a pearl. It is a separate object so the fish's own scaling never distorts it.
        void UpdateLure()
        {
            if (lure == null)
            {
                if (Juice.BubbleSprite == null) return;
                lure = new GameObject("Lure").AddComponent<SpriteRenderer>();
                lure.sprite = Juice.BubbleSprite;
            }

            lure.enabled = Fish.IsAlive;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f + wanderPhase);
            lure.transform.position = Fish.Position + Fish.Forward * (0.75f * Fish.Size)
                                      + Vector3.up * (0.3f * Fish.Size) + Vector3.back * (0.3f * Fish.Size);
            lure.transform.localScale = Vector3.one * (Mathf.Clamp(0.25f * Fish.Size, 0.5f, 1.2f) * (0.9f + 0.2f * pulse));
            lure.color = new Color(1f, 0.88f, 0.35f, 0.75f + 0.25f * pulse);
        }

        public void Init(Vector3 direction, float cruiseSpeed)
        {
            direction.z = 0f;
            heading = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.right;
            // An anglerfish barely moves: it waits.
            if (Fish.Trait == FishTrait.Lure) cruiseSpeed *= 0.2f;
            this.cruiseSpeed = cruiseSpeed;
            wanderPhase = Random.value * Mathf.PI * 2f;
            turnPhase = Random.value * Mathf.PI * 2f;
            wanderFrequency = Random.Range(0.4f, 1.1f);
            nextLungeAt = Time.time + Random.Range(0.5f, 2.5f);
            Fish.Velocity = heading * cruiseSpeed;
            Fish.Face(heading, true);
        }

        /// <summary>Makes this fish keep its place next to another one instead of wandering by itself.</summary>
        public void Follow(AIFish leader, Vector3 offset)
        {
            this.leader = leader;
            schoolOffset = offset;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (Fish.Trait == FishTrait.Lure) UpdateLure();
            if (gm == null || !Fish.IsAlive) return;

            float dt = Time.deltaTime;
            Vector3 pos = Fish.Position;
            float acceleration = cruiseSpeed * 3f;

            Vector3 desired;
            if (leader != null && leader.Fish != null && leader.Fish.IsAlive)
            {
                // In a school: match the leader and close up on your own place in the formation.
                heading = leader.heading;
                desired = leader.Fish.Velocity + (leader.Fish.Position + schoolOffset - pos) * 1.5f;
                desired = Vector3.ClampMagnitude(desired, cruiseSpeed * 1.8f);
            }
            else
            {
                // Cruise across the view with a gentle meander; the spawner removes fish that leave it.
                float turn = Mathf.Sin(Time.time * wanderFrequency * 0.6f + turnPhase) * 7f;
                heading = Quaternion.Euler(0f, 0f, turn * dt) * heading;

                desired = heading * cruiseSpeed
                          + Vector3.up * (Mathf.Sin(Time.time * wanderFrequency + wanderPhase) * cruiseSpeed * 0.25f);
            }

            var player = gm.Player;
            bool playerAround = player != null && gm.State == GameState.Playing && player.IsAlive;
            Vector3 to = playerAround ? player.Position - pos : Vector3.zero;
            float dist = to.magnitude;
            if (dist < 0.001f) playerAround = false;

            float playerSpeed = gm.PlayerMaxSpeed;
            bool canHunt = playerAround && gm.CanEat(Fish, player) && !gm.PlayerInvulnerable;

            if (Fish.Trait == FishTrait.Puffer)
                UpdatePuffer(gm, player, playerAround, dist, dt);

            switch (mode)
            {
                case Mode.Cruise:
                    if (!playerAround) break;

                    if (canHunt && dist < (3f + 1.4f * Fish.Size) * lungeRange && Time.time >= nextLungeAt &&
                        gm.TryStartLunge(Fish))
                    {
                        mode = Mode.WindUp;
                        modeUntil = Time.time + windUpSeconds;
                        lungeDirection = to / dist;
                        Fish.Threatening = true;
                        Fish.Punch();
                    }
                    else if (canHunt && dist < 2.5f + 1.2f * Fish.Size && Fish.Trait != FishTrait.Lure)
                    {
                        // Hunt, but never faster than the player can escape.
                        desired = to / dist * Mathf.Min(cruiseSpeed * 1.6f, playerSpeed * 0.8f);
                    }
                    else if (gm.Magnet && gm.CanEat(player, Fish) && dist < 5f + 3f * player.Size &&
                             (Fish.Trait != FishTrait.Poison || gm.Frenzy))
                    {
                        // Magnet power-up: dinner swims to the player.
                        desired = to / dist * Mathf.Max(cruiseSpeed * 2f, playerSpeed * 0.9f);
                        acceleration = cruiseSpeed * 8f;
                    }
                    else if (puffed)
                    {
                        // Blown up like a ball: it can only bob along.
                        desired *= 0.3f;
                    }
                    else if (gm.CanEat(player, Fish) && dist < 2f + 1.5f * player.Size &&
                             (Fish.Trait != FishTrait.Poison || gm.Frenzy))
                    {
                        desired = -to / dist * Mathf.Min(cruiseSpeed * 1.7f, playerSpeed * 0.75f);
                    }
                    break;

                case Mode.WindUp:
                    if (!canHunt)
                    {
                        // The player died, went into a frenzy or outgrew it: call it off.
                        mode = Mode.Cruise;
                        Fish.Threatening = false;
                        break;
                    }

                    // Stop almost dead, nose tracking the player, then commit to wherever they are.
                    lungeDirection = to / dist;
                    desired = lungeDirection * (0.2f * Fish.Size);
                    acceleration = cruiseSpeed * 8f;
                    if (Time.time >= modeUntil)
                    {
                        mode = Mode.Lunge;
                        modeUntil = Time.time + lungeSeconds;
                        lungeSpeed = Mathf.Max(cruiseSpeed * 2f, playerSpeed * lungeSpeedVsPlayer);
                        Fish.Velocity = lungeDirection * lungeSpeed;
                        gm.OnPredatorLunged(Fish, lungeDirection);
                    }
                    break;

                case Mode.Lunge:
                    desired = lungeDirection * lungeSpeed;
                    acceleration = lungeSpeed * 10f;
                    if (Time.time >= modeUntil)
                    {
                        EndLunge();
                        gm.OnLungeMissed(Fish);
                    }
                    break;

                case Mode.Tired:
                    desired = heading * (cruiseSpeed * 0.4f);
                    acceleration = Mathf.Max(acceleration, lungeSpeed * 2f);
                    if (Time.time >= modeUntil) mode = Mode.Cruise;
                    break;
            }

            // Stay between the sea bed and the surface (or the cave roof), looking a little ahead so
            // the fish rises over a slope instead of ploughing into it.
            float half = Fish.Size * 0.5f;
            float ahead = pos.x + Mathf.Sign(Fish.Velocity.x) * (1.5f + Fish.Size);
            World.Limits(pos.x, half, out float low, out float high);
            World.Limits(ahead, half, out float lowAhead, out float highAhead);
            low = Mathf.Max(low, lowAhead);
            high = Mathf.Min(high, highAhead);
            if (high > low)
            {
                if (pos.y < low + 0.3f) desired.y = Mathf.Max(desired.y, cruiseSpeed * 0.8f);
                else if (pos.y > high - 0.3f) desired.y = Mathf.Min(desired.y, -cruiseSpeed * 0.8f);
            }

            desired.z = 0f;
            Fish.Velocity = Vector3.MoveTowards(Fish.Velocity, desired, acceleration * dt);

            Vector3 next = World.Constrain(pos, pos + Fish.Velocity * dt, half, out bool blocked);
            if (blocked)
            {
                // A wall: turn round and swim back the other way. A lunge that hits one is over.
                if (mode == Mode.Lunge) EndLunge();
                heading = new Vector3(-heading.x, heading.y, 0f);
                Fish.Velocity = new Vector3(-Fish.Velocity.x, Fish.Velocity.y, 0f);
            }

            next = Rock.PushOut(next, Fish.Radius);
            transform.position = World.Constrain(next, next, half, out _);
        }

        void EndLunge()
        {
            mode = Mode.Tired;
            modeUntil = Time.time + TiredSeconds;
            nextLungeAt = Time.time + Random.Range(3.5f, 6f);
            Fish.Threatening = false;

            // Carry on in the direction it ended up going.
            heading = new Vector3(lungeDirection.x >= 0f ? 1f : -1f, 0f, 0f);
        }

        // A puffer blows up when a player that is big enough to eat it comes close. It cannot hold it
        // for ever: once it tires it has to deflate and catch its breath, and that is when to strike.
        void UpdatePuffer(GameManager gm, Fish player, bool playerAround, float dist, float dt)
        {
            bool threat = playerAround && !gm.Frenzy &&
                          player.Size >= Fish.Size * gm.eatMargin &&
                          dist < 2.5f + 1.5f * player.Size;

            if (puffed)
            {
                puffStamina -= dt / PuffHoldSeconds;
                puffCalm = threat ? 0f : puffCalm + dt;
                if (puffStamina <= 0f || puffCalm > PuffCalmSeconds || gm.Frenzy) puffed = false;
            }
            else
            {
                puffStamina = Mathf.Min(1f, puffStamina + dt / PuffRecoverSeconds);
                if (threat && puffStamina >= 1f)
                {
                    puffed = true;
                    puffCalm = 0f;
                }
            }

            Fish.Puff = Mathf.MoveTowards(Fish.Puff, puffed ? 1f : 0f, dt / PuffUpSeconds);
        }
    }
}
