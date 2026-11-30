using UnityEngine;
using UnityEngine.InputSystem;

namespace FishTank
{
    /// <summary>
    /// 2.5D arcade swimming in the style of mobile shark / fish games: a 3D fish in a 3D scene that
    /// only ever moves on the X/Y plane (Z stays 0), seen from the side. The fish keeps swimming the
    /// way it is pointing and curves round towards where you steer. The camera follows by itself.
    ///
    /// Steer: mouse - the fish chases the cursor (further away = faster, on top of it = stop)
    ///        touch - drag anywhere, like a floating joystick
    ///        WASD / arrows / gamepad left stick (W = up, S = down)
    /// Boost: hold left mouse button, Space / Shift, gamepad A / right trigger, or a second finger.
    ///        Drains the boost bar; it refills by itself and a little with every fish eaten.
    /// </summary>
    [RequireComponent(typeof(Fish))]
    public class PlayerFish : MonoBehaviour
    {
        public float baseSpeed = 4.5f;
        public float speedPerSize = 1.3f;
        [Tooltip("How fast the fish gets up to speed, in multiples of its top speed per second.")]
        public float acceleration = 2.5f;
        [Tooltip("How fast the fish coasts to a stop when you let go.")]
        public float braking = 1.1f;
        [Tooltip("How quickly the fish curves round to a new direction, in degrees per second.")]
        public float turnRate = 300f;
        [Tooltip("How quickly steering input is smoothed. Lower = floatier, higher = more direct.")]
        public float steerSmoothing = 9f;

        [Header("Boost")]
        public float boostSpeedMultiplier = 1.9f;
        [Tooltip("Seconds of boost in a full bar.")]
        public float boostSeconds = 2.2f;
        [Tooltip("Seconds to refill an empty bar.")]
        public float boostRefillSeconds = 4f;
        [Tooltip("Fraction of the bar given back for each fish eaten.")]
        public float boostPerMeal = 0.12f;

        [Header("Jumping")]
        [Tooltip("Upward speed needed to leap out of the water, as a fraction of normal top speed. " +
                 "Swimming hard straight up, or boosting at an angle, is enough.")]
        public float breachSpeed = 0.85f;
        [Tooltip("Pull back down while out of the water, in world units per second squared.")]
        public float gravity = 28f;
        [Tooltip("Extra kick on leaving the water, so a breach carries a little higher.")]
        public float breachKick = 1.15f;
        [Tooltip("Fraction of the fall speed kept on diving back in.")]
        public float reentryKeep = 0.75f;

        Fish fish;
        float headingAngle;      // direction of travel on screen: 0 = right, 90 = up
        float speed;
        Vector2 smoothSteer;
        float boost = 1f;
        bool boosting;
        bool boostEmptied;
        float boostRestAt;
        float nextTrailTime;
        bool useMouse;
        float knockedUntil;
        float slowUntil;
        bool airborne;

        public float MaxSpeed => baseSpeed + speedPerSize * fish.Size;
        public bool IsBoosting => boosting;
        /// <summary>How full the boost bar is, 0..1.</summary>
        public float Boost01 => boost;
        /// <summary>True while the fish is in the air after leaping out of the water.</summary>
        public bool IsAirborne => airborne;

        void Awake()
        {
            fish = GetComponent<Fish>();
        }

        public void OnAte()
        {
            boost = Mathf.Clamp01(boost + boostPerMeal);
            if (boost > 0.2f) boostEmptied = false;
        }

        /// <summary>Thrown back out of control for a moment, e.g. off a puffer's spikes.</summary>
        public void Knock(Vector3 direction)
        {
            if (direction.sqrMagnitude < 1e-6f) direction = Vector3.up;
            headingAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            speed = MaxSpeed * 1.6f;
            knockedUntil = Time.time + 0.3f;
        }

        /// <summary>Swims sluggishly for a while, e.g. after eating something poisonous.</summary>
        public void Slow(float seconds) => slowUntil = Time.time + seconds;

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !fish.IsAlive)
            {
                boosting = false;
                airborne = false;
                speed = 0f;
                return;
            }

            if (gm.Paused) return;

            float dt = Time.deltaTime;
            if (airborne)
            {
                UpdateAirborne(gm, dt);
                return;
            }

            bool playing = gm.State == GameState.Playing;
            float max = MaxSpeed;
            if (Time.time < slowUntil) max *= 0.6f;
            if (gm.Frenzy) max *= 1.15f;

            // x = right on screen, y = up; length 0..1 is how hard the player is pushing.
            Vector2 rawSteer = playing && Time.time >= knockedUntil ? ReadSteer() : Vector2.zero;

            // Ease the input in and out so taps, key presses and the mouse reaching the fish never
            // switch the swimming on and off abruptly. A knock-back cuts it at once.
            if (Time.time < knockedUntil) smoothSteer = Vector2.zero;
            else smoothSteer = Vector2.Lerp(smoothSteer, rawSteer, 1f - Mathf.Exp(-steerSmoothing * dt));
            Vector2 steer = smoothSteer;
            float push = steer.magnitude;

            UpdateBoost(gm, playing && push > 0.05f, dt);

            // Curve round towards the wanted direction instead of snapping to it.
            if (push > 0.05f)
            {
                float wanted = Mathf.Atan2(steer.y, steer.x) * Mathf.Rad2Deg;
                // Turn a bit slower while barely pushing so a gentle drift doesn't whip round.
                float turnScale = Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(push * 1.5f));
                headingAngle = Mathf.MoveTowardsAngle(headingAngle, wanted, turnRate * turnScale * dt);
            }

            float topSpeed = max * (boosting ? boostSpeedMultiplier : 1f);
            float wantSpeed = topSpeed * Mathf.Max(push < 0.05f ? 0f : push, boosting ? 1f : 0f);
            // Ease the speed towards the target: quick to build, slow to bleed off, so the fish glides.
            float rate = wantSpeed > speed ? acceleration : braking;
            float ease = 1f - Mathf.Exp(-rate * dt);
            speed = Mathf.Lerp(speed, wantSpeed, ease);
            // Stops the long exponential tail from creeping forever.
            if (wantSpeed <= 0f && speed < 0.05f) speed = 0f;

            float rad = headingAngle * Mathf.Deg2Rad;
            var heading = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
            fish.Velocity = heading * speed;

            if (boosting && Time.time >= nextTrailTime)
            {
                nextTrailTime = Time.time + 0.04f;
                gm.OnPlayerDashTrail(-heading);
            }

            Vector3 pos = fish.Position + fish.Velocity * dt;
            float half = fish.Size * 0.5f;

            // Fast enough on the way up and the fish bursts out through the surface.
            if (playing && CanBreach(pos.x, half) && pos.y > World.TopY - half &&
                fish.Velocity.y >= breachSpeed * MaxSpeed)
            {
                airborne = true;
                boosting = false;
                fish.Velocity *= breachKick;
                gm.OnPlayerSplash(new Vector3(pos.x, World.TopY, 0f), fish.Velocity.magnitude / MaxSpeed);
                transform.position = pos;
                return;
            }

            // Stay in the water: between the sea bed and the surface (or the cave roof), always on the
            // Z = 0 plane. Slopes are slid along; cliffs and the island's flanks are walls.
            pos = World.Constrain(fish.Position, pos, half, out _);

            // Rocks that reach the swimming plane are solid: the fish slides round or over them.
            pos = Rock.PushOut(pos, fish.Radius);
            pos = World.Constrain(pos, pos, half, out _);
            transform.position = pos;
        }

        /// <summary>Open sky above: not under the island's rock or a shore.</summary>
        static bool CanBreach(float x, float half) =>
            World.Ceiling(x) > World.TopY + 50f && World.Floor(x) < World.TopY - half * 2f;

        // Out of the water: no swimming, just a ballistic arc. The nose follows the flight path, so the
        // fish tips over at the top and dives back in head first.
        void UpdateAirborne(GameManager gm, float dt)
        {
            boosting = false;
            float half = fish.Size * 0.5f;
            Vector3 from = fish.Position;
            Vector3 v = fish.Velocity + Vector3.down * (gravity * dt);
            Vector3 pos = from + v * dt;
            pos.z = 0f;
            pos.x = Mathf.Clamp(pos.x, -World.HalfWidth, World.HalfWidth);

            if (pos.y <= World.TopY - half && World.IsOpen(pos.x, World.TopY - half, half))
            {
                // Splash down and swim on in the direction of the dive.
                airborne = false;
                pos.y = World.TopY - half;
                v *= reentryKeep;
                speed = v.magnitude;
                if (speed > 1e-3f) headingAngle = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
                gm.OnPlayerSplash(new Vector3(pos.x, World.TopY, 0f), speed / MaxSpeed);
            }
            else
            {
                // Coming down on dry land (the island over the cave, a beach): bounce off towards the water.
                bool island = World.InCave(pos.x);
                float landTop = island ? World.IslandTop(pos.x) : World.Floor(pos.x);
                if (!CanBreach(pos.x, half) && pos.y - half * 0.5f < landTop)
                {
                    float away = island
                        ? Mathf.Sign(pos.x - (World.CaveMin + World.CaveMax) * 0.5f)
                        : -Mathf.Sign(pos.x);
                    v.x = away * Mathf.Max(Mathf.Abs(v.x) * 0.5f, 4f);
                    v.y = Mathf.Max(v.y, 3f);
                    pos = from;
                }
            }

            fish.Velocity = v;
            transform.position = pos;
        }

        void UpdateBoost(GameManager gm, bool moving, float dt)
        {
            // The short delay stops the click that started the game from also boosting.
            bool held = moving && Time.time > gm.StartedAt + 0.25f && BoostHeld();
            bool was = boosting;
            boosting = held && boost > 0f && !boostEmptied;

            if (gm.UnlimitedBoost)
            {
                // A feeding frenzy (or the rush power-up) never runs out of breath.
                boost = 1f;
                boostEmptied = false;
                if (boosting && !was) gm.OnPlayerDashed(-fish.Forward);
            }
            else if (boosting)
            {
                boost = Mathf.Max(0f, boost - dt / boostSeconds);
                boostRestAt = Time.time + 0.4f;
                // Run it dry and it has to recover a little before it works again.
                if (boost <= 0f) boostEmptied = true;
                if (!was) gm.OnPlayerDashed(-fish.Forward);
            }
            else if (Time.time >= boostRestAt)
            {
                boost = Mathf.Min(1f, boost + dt / boostRefillSeconds);
                if (boost > 0.2f) boostEmptied = false;
            }
        }

        static bool BoostHeld()
        {
            var k = Keyboard.current;
            if (k != null && (k.spaceKey.isPressed || k.leftShiftKey.isPressed || k.rightShiftKey.isPressed))
                return true;

            var m = Mouse.current;
            if (m != null && m.leftButton.isPressed) return true;

            var g = Gamepad.current;
            if (g != null && (g.buttonSouth.isPressed || g.rightTrigger.isPressed || g.rightShoulder.isPressed))
                return true;

            // Touch: steer with one finger, hold a second finger down to boost.
            var t = Touchscreen.current;
            return t != null && t.touches.Count > 1 && t.touches[1].press.isPressed;
        }

        /// <summary>Wanted direction on screen (x = right, y = up) with length 0..1.</summary>
        Vector2 ReadSteer()
        {
            // Touch: wherever the finger lands becomes the centre of a floating joystick.
            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.isPressed)
            {
                Vector2 drag = touch.primaryTouch.position.ReadValue() - touch.primaryTouch.startPosition.ReadValue();
                drag /= Screen.height * 0.12f;
                return drag.magnitude > 0.15f ? Vector2.ClampMagnitude(drag, 1f) : Vector2.zero;
            }

            Vector2 v = Vector2.zero;

            var k = Keyboard.current;
            if (k != null)
            {
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
            }

            var g = Gamepad.current;
            if (g != null) v += g.leftStick.ReadValue();

            // Keys or stick take over from the mouse until the mouse is moved or clicked again.
            var m = Mouse.current;
            if (v.sqrMagnitude > 0.01f)
            {
                useMouse = false;
                return Vector2.ClampMagnitude(v, 1f);
            }
            if (m != null && (m.delta.ReadValue().sqrMagnitude > 4f || m.leftButton.isPressed)) useMouse = true;

            // Mouse: chase the cursor. Further away = faster; right on top of the fish = stop.
            // The comparison is done on screen, so it stays right however the camera has swung.
            var cam = Camera.main;
            if (useMouse && m != null && cam != null)
            {
                Vector3 fishOnScreen = cam.WorldToScreenPoint(fish.Position);
                if (fishOnScreen.z > 0f)
                {
                    Vector2 delta = m.position.ReadValue() - (Vector2)fishOnScreen;
                    float unit = Screen.height * 0.5f / Mathf.Max(0.1f, ViewHalfHeight());   // pixels per world unit
                    Vector2 world = delta / unit;
                    float dead = 0.3f * fish.Size;
                    float distance = world.magnitude;
                    if (distance > dead)
                    {
                        // Starts from zero at the edge of the dead zone and builds smoothly, so the fish
                        // eases to a halt on the cursor instead of lurching on and off.
                        float t = Mathf.Clamp01((distance - dead) / (fish.Size * 3f));
                        return world / distance * (t * t * (3f - 2f * t));
                    }
                }
            }

            return Vector2.zero;
        }

        static float ViewHalfHeight()
        {
            var gm = GameManager.Instance;
            return gm != null && gm.cameraRig != null ? gm.cameraRig.HalfHeight : 6f;
        }
    }
}
