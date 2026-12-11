using BillionCansFactory.Audio;
using BillionCansFactory.Core;
using BillionCansFactory.UI;
using BillionCansFactory.VFX;
using UnityEngine;

namespace BillionCansFactory.World
{
    /// <summary>
    /// Batch A extras: the golden can event (V2.1 doc idea 1) plus
    /// lifetime play-time / player-position feeding for GameStats
    /// (stats screen + worker motivation aura).
    ///
    /// Every ~3 minutes a glowing golden can appears above a random
    /// pile (only piles whose yard is open). Walking into it grants
    /// x2 sell prices for 30 seconds (GameStats.EarningsMultiplier,
    /// read by EconomyService; TouchHUD shows the countdown). If it
    /// is not collected within 45 seconds it despawns and the timer
    /// restarts. All visuals are DefaultMaterial primitives.
    /// </summary>
    public class BatchAExtras : MonoBehaviour
    {
        private const float SpawnInterval = 180f;
        private const float FirstSpawnDelay = 90f;
        private const float Lifetime = 45f;
        private const float CollectRadius = 1.8f;
        private const float BoostSeconds = 30f;

        private Transform _player;
        private Vector3[] _pilePositions;
        private string[] _pileZoneIds; // "" = always open
        private GameObject _goldenCan;
        private float _spawnTimer = FirstSpawnDelay;
        private float _lifeTimer;
        private float _baseY;

        public void Init(Transform player, Vector3[] pilePositions,
            string[] pileZoneIds)
        {
            _player = player;
            _pilePositions = pilePositions;
            _pileZoneIds = pileZoneIds;
        }

        private void Update()
        {
            GameStats.PlaytimeSeconds += Time.deltaTime;
            if (_player != null)
            {
                GameStats.PlayerPosition = _player.position;
                GameStats.HasPlayerPosition = true;
            }

            if (_goldenCan != null)
            {
                _lifeTimer -= Time.deltaTime;
                float bob = Mathf.Sin(Time.time * 2.4f) * 0.18f;
                var pos = _goldenCan.transform.position;
                pos.y = _baseY + bob;
                _goldenCan.transform.position = pos;
                _goldenCan.transform.Rotate(0f, 90f * Time.deltaTime, 0f);
                if (_player != null &&
                    Vector3.Distance(_player.position, pos) < CollectRadius)
                {
                    Collect();
                    return;
                }
                if (_lifeTimer <= 0f) Despawn();
                return;
            }

            if (GameStats.GoldenActive) return; // no overlap with boost
            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f) Spawn();
        }

        private void Spawn()
        {
            _spawnTimer = SpawnInterval;
            if (_pilePositions == null || _pilePositions.Length == 0) return;
            var unlocks = ServiceRegistry.Get<Progression.UnlockService>();
            // Pick a random open pile (main pile always qualifies).
            Vector3 spot = _pilePositions[0];
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int i = Random.Range(0, _pilePositions.Length);
                string zone = _pileZoneIds != null && i < _pileZoneIds.Length
                    ? _pileZoneIds[i] : string.Empty;
                if (string.IsNullOrEmpty(zone) || unlocks == null ||
                    unlocks.IsUnlocked(zone))
                {
                    spot = _pilePositions[i];
                    break;
                }
            }

            _goldenCan = new GameObject("GoldenCan");
            _baseY = 1.6f;
            _goldenCan.transform.position =
                new Vector3(spot.x, _baseY, spot.z);
            var gold = new Color(1f, 0.78f, 0.15f);
            Part(PrimitiveType.Cylinder, Vector3.zero,
                new Vector3(0.55f, 0.5f, 0.55f), gold, emissive: true);
            Part(PrimitiveType.Cylinder, Vector3.zero,
                new Vector3(0.58f, 0.18f, 0.58f),
                new Color(1f, 0.55f, 0.1f), emissive: true);
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.52f, 0f),
                new Vector3(0.46f, 0.05f, 0.46f),
                new Color(1f, 0.9f, 0.45f), emissive: true);
            var lightGO = new GameObject("GoldenGlow");
            lightGO.transform.SetParent(_goldenCan.transform, false);
            var glow = lightGO.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = gold;
            glow.range = 6f;
            glow.intensity = 1.2f;
            glow.shadows = LightShadows.None;
            PolishFx.Sparkle(_goldenCan.transform,
                new Color(1f, 0.85f, 0.3f)); // Batch G

            _lifeTimer = Lifetime;
            GameEvents.RaiseToast(Strings.GoldenCanAppeared);
        }

        private void Part(PrimitiveType type, Vector3 localPos,
            Vector3 scale, Color color, bool emissive)
        {
            var part = GameObject.CreatePrimitive(type);
            part.transform.SetParent(_goldenCan.transform, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;
            var collider = part.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = part.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.material = emissive
                    ? DefaultMaterial.Emissive(color, 0.9f)
                    : DefaultMaterial.Shared(color);
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void Collect()
        {
            Despawn();
            GameStats.ActivateGolden(BoostSeconds);
            GameEvents.RaiseToast(Strings.GoldenCanCollected);
            AudioManager.PlayBuy();
            Haptics.Play();
        }

        private void Despawn()
        {
            if (_goldenCan != null) Destroy(_goldenCan);
            _goldenCan = null;
            _spawnTimer = SpawnInterval;
        }
    }
}
