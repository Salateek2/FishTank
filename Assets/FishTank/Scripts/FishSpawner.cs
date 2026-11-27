using System.Collections.Generic;
using UnityEngine;

namespace FishTank
{
    /// <summary>
    /// Keeps the water around the player populated. Fish swim in from off the sides of the screen at
    /// every height, sized relative to the player: mostly prey, some rivals, a few predators.
    /// </summary>
    public class FishSpawner : MonoBehaviour
    {
        public int targetCount = 28;
        public float spawnInterval = 0.25f;
        [Range(0f, 1f)] public float preyChance = 0.55f;
        [Range(0f, 1f)] public float rivalChance = 0.25f;
        [Tooltip("Share of fish that swim right along the sea bed, between the leaves growing there.")]
        [Range(0f, 1f)] public float bottomChance = 0.3f;

        [Header("Schools")]
        [Tooltip("Chance that a spawn turns into a whole school of small fish.")]
        [Range(0f, 1f)] public float schoolChance = 0.1f;
        [Tooltip("Fewest and most fish in a school.")]
        public Vector2Int schoolSize = new Vector2Int(5, 8);
        public int maxSchools = 2;

        readonly List<AIFish> spawned = new List<AIFish>();
        float nextSpawnTime;
        bool prewarmed;

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.database == null || gm.cameraRig == null || gm.Player == null) return;

            var rig = gm.cameraRig;
            float range = rig.ViewRange;
            Vector3 centre = gm.Player.Position;

            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                var ai = spawned[i];
                if (ai == null || !ai.Fish.IsAlive)
                {
                    spawned.RemoveAt(i);
                    continue;
                }

                Vector3 to = ai.Fish.Position - centre;
                if (Mathf.Abs(to.x) > range * 1.3f + 8f + ai.Fish.Size)
                {
                    Destroy(ai.gameObject);
                    spawned.RemoveAt(i);
                }
            }

            // Fill the view at once when the scene starts, then top it up from out of sight.
            if (!prewarmed)
            {
                prewarmed = true;
                for (int i = 0; i < targetCount * 3 && spawned.Count < targetCount; i++)
                    Spawn(gm, centre, range, true);
                return;
            }

            if (spawned.Count < targetCount && Time.time >= nextSpawnTime)
            {
                nextSpawnTime = Time.time + spawnInterval;
                Spawn(gm, centre, range, false);
            }
        }

        void Spawn(GameManager gm, Vector3 centre, float range, bool anywhere)
        {
            var all = gm.database.fish;
            if (all == null || all.Length == 0) return;

            float p = gm.Player.TargetSize;

            float roll = Random.value;
            float wanted;
            if (roll < preyChance) wanted = Random.Range(0.3f, 0.8f) * p;
            else if (roll < preyChance + rivalChance) wanted = Random.Range(0.9f, 1.6f) * p;
            else wanted = Random.Range(1.6f, 3f) * p;

            Fish prefab = PickSpecies(all, wanted);
            if (prefab == null) return;
            float size = prefab.baseSize * Mathf.Clamp(wanted / prefab.baseSize, 0.75f, 1.3f);

            // Now and then a whole school comes through instead: easy pickings, and a combo waiting
            // to happen. They are allowed to grow with the player so they stay worth chasing.
            bool school = false;
            bool pack = Fish.TraitOf(prefab.speciesName) == FishTrait.Pack;
            if (pack)
            {
                // Piranhas come three or four together, but only one pack at a time.
                school = Count(FishTrait.Pack) < 2 && Random.value < 0.6f;
            }
            else if (CountSchools() < maxSchools)
            {
                if (Fish.TraitOf(prefab.speciesName) == FishTrait.School)
                {
                    // Schooling species still turn up alone most of the time.
                    school = Random.value < 0.35f;
                }
                else if (Random.value < schoolChance)
                {
                    Fish schooler = PickSchooler(all);
                    if (schooler != null)
                    {
                        prefab = schooler;
                        school = true;
                        size = Mathf.Clamp(Random.Range(0.3f, 0.5f) * p,
                            prefab.baseSize * 0.75f, prefab.baseSize * 2.5f);
                    }
                }
            }

            // Enter from just off the left or right of the screen (or anywhere when pre-filling),
            // at any height the player can see, on the same Z = 0 plane the player swims on.
            bool fromLeft = Random.value < 0.5f;
            float side = anywhere
                ? Random.Range(-range, range)
                : (fromLeft ? -1f : 1f) * (range + size * 0.6f);

            float half = size * 0.5f;
            var pos = new Vector3(
                centre.x + side,
                centre.y + Random.Range(-1.3f, 1.3f) * gm.cameraRig.HalfHeight,
                0f);

            // Only where there is water: not past the shores, inside the island or in a gap too tight.
            if (Mathf.Abs(pos.x) > World.HalfWidth) return;
            World.Limits(pos.x, half, out float low, out float high);
            if (high < low + 0.6f) return;
            pos.y = Mathf.Clamp(pos.y, low + 0.1f, high - 0.3f);

            // Some fish are bottom dwellers: they come in low and level, down among the leaf beds.
            // Only when the sea bed is in view, so they never appear out of sight below the screen.
            bool bottom = Random.value < bottomChance && low > centre.y - gm.cameraRig.HalfHeight;
            if (bottom) pos.y = Mathf.Min(low + Random.Range(0.1f, 1.2f), high - 0.3f);

            // Never drop a fish right on top of the player.
            if ((pos - centre).magnitude < 3f + size * 1.5f + p) return;

            // Swim across the screen, drifting a little up or down.
            float direction = anywhere ? (Random.value < 0.5f ? -1f : 1f) : (fromLeft ? 1f : -1f);
            var heading = new Vector3(direction, bottom ? 0f : Random.Range(-0.15f, 0.15f), 0f);
            float speed = (1.2f + 0.5f * size) * Random.Range(0.8f, 1.2f);

            AIFish leader = SpawnOne(prefab, pos, size, heading, speed);
            if (!school) return;

            // The rest of the school trails behind the leader in a loose cloud.
            int followers = (pack ? Random.Range(3, 5) : Random.Range(schoolSize.x, schoolSize.y + 1)) - 1;
            for (int i = 0; i < followers; i++)
            {
                var offset = new Vector3(
                    -direction * Random.Range(0.4f, 2.6f) * size * 1.6f,
                    Random.Range(-1f, 1f) * size * 2.2f,
                    0f);

                Vector3 at = pos + offset;
                World.Limits(at.x, half, out float lowAt, out float highAt);
                if (Mathf.Abs(at.x) > World.HalfWidth || highAt < lowAt + 0.6f) continue;
                at.y = Mathf.Clamp(at.y, lowAt + 0.1f, highAt - 0.3f);
                if ((at - centre).magnitude < 3f + size * 1.5f + p) continue;

                AIFish follower = SpawnOne(prefab, at, size * Random.Range(0.85f, 1.1f), heading, speed);
                follower.Follow(leader, offset);
            }
        }

        AIFish SpawnOne(Fish prefab, Vector3 position, float size, Vector3 heading, float speed)
        {
            Fish fish = Instantiate(prefab, position, Quaternion.identity, transform);
            fish.name = prefab.speciesName;
            fish.SetSize(size, true);

            var ai = fish.gameObject.AddComponent<AIFish>();
            ai.Init(heading, speed);
            spawned.Add(ai);
            return ai;
        }

        // Schools are counted by their members, so one that has been eaten down to a straggler or
        // two no longer stops the next one from arriving.
        int CountSchools() => Count(FishTrait.School) / Mathf.Max(1, schoolSize.x);

        int Count(FishTrait trait)
        {
            int members = 0;
            foreach (var ai in spawned)
                if (ai != null && ai.Fish.IsAlive && ai.Fish.Trait == trait) members++;
            return members;
        }

        static Fish PickSchooler(Fish[] all)
        {
            Fish pick = null;
            int seen = 0;
            foreach (var f in all)
            {
                if (f == null || Fish.TraitOf(f.speciesName) != FishTrait.School) continue;
                if (Random.Range(0, ++seen) == 0) pick = f;
            }
            return pick;
        }

        // Picks randomly among the three species whose natural size is closest to the wanted size.
        static Fish PickSpecies(Fish[] all, float wanted)
        {
            const int pool = 3;
            var best = new Fish[pool];
            var bestScore = new float[pool];
            int found = 0;

            foreach (var f in all)
            {
                if (f == null) continue;
                float score = Mathf.Abs(Mathf.Log(f.baseSize / wanted));
                int slot = found < pool ? found++ : -1;
                if (slot < 0)
                {
                    int worst = 0;
                    for (int i = 1; i < pool; i++)
                        if (bestScore[i] > bestScore[worst]) worst = i;
                    if (score < bestScore[worst]) slot = worst;
                }

                if (slot >= 0)
                {
                    best[slot] = f;
                    bestScore[slot] = score;
                }
            }

            return found == 0 ? null : best[Random.Range(0, found)];
        }
    }
}
