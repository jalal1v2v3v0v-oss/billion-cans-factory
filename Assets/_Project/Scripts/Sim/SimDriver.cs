#if BCF_SIM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Factory;
using BillionCansFactory.Player;
using BillionCansFactory.UI;
using BillionCansFactory.World;
using UnityEngine;
using UnityEngine.UI;

namespace BillionCansFactory.Sim
{
    /// <summary>
    /// Play-simulation driver (2026-12-11, user-approved): runs the real
    /// game on Muse's Linux VM, walks the player through a scripted tour
    /// (menu -> spawn/tutorial -> heap collect -> kiosk sell -> sorter
    /// feed -> shop buy -> machine panel -> monument -> North gate ->
    /// stats), captures a screenshot at each stop and asserts the state
    /// changes a phone player would cause.
    ///
    /// Compiled ONLY when the BCF_SIM scripting define is set, which the
    /// Editor SimBuild script sets for the Standalone target group only —
    /// the Android release build never contains this code. Also inert
    /// unless launched with -bcf-sim. Movement is injected through the
    /// real TouchJoystick value and interactions through the real
    /// PlayerInputReader button queue, so the tour exercises the same
    /// code paths as touch input. Private fields (joystick value,
    /// camera pitch, shop rows) are set/read by reflection so no game
    /// code had to change for the harness.
    ///
    /// Args: -bcf-sim -bcf-sim-out &lt;dir&gt;   (shots + sim-results.txt)
    /// </summary>
    public class SimDriver : MonoBehaviour
    {
        private string _outDir;
        private readonly StringBuilder _report = new StringBuilder();
        private int _passed;
        private int _failed;
        private readonly List<string> _notes = new List<string>();

        private PlayerController _player;
        private PlayerInputReader _input;
        private PlayerInventory _inventory;
        private PlayerInteractor _interactor;
        private TouchJoystick _joystick;
        private FirstPersonCamera _fpsCam;
        private Wallet _wallet;
        private long _soldCans;
        private long _fedCans;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-bcf-sim") < 0) return;
            var go = new GameObject("SimDriver");
            DontDestroyOnLoad(go);
            go.AddComponent<SimDriver>();
        }

        private void Awake()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-bcf-sim-out");
            _outDir = i >= 0 && i + 1 < args.Length
                ? args[i + 1]
                : Path.Combine(Application.persistentDataPath, "bcf-sim");
            Directory.CreateDirectory(_outDir);
            Screen.SetResolution(1280, 720, false);
            GameStats.OnSold += (count, coins, processed) => _soldCans += count;
            GameEvents.OnCansFed += count => _fedCans += count;
        }

        private void Start() => StartCoroutine(Tour());

        // ---------- reporting ----------

        private void Log(string line)
        {
            Debug.Log("[SIM] " + line);
            _report.AppendLine(line);
        }

        private void Check(string name, bool ok, string detail = "")
        {
            if (ok) _passed++; else _failed++;
            Log((ok ? "PASS " : "FAIL ") + name +
                (string.IsNullOrEmpty(detail) ? "" : " — " + detail));
        }

        private void Note(string note)
        {
            _notes.Add(note);
            Log("NOTE " + note);
        }

        // ---------- reflection helpers (sim-only) ----------

        private static void SetPrivate(object obj, string field, object value)
        {
            FieldInfo f = obj.GetType().GetField(field,
                BindingFlags.Instance | BindingFlags.NonPublic);
            f?.SetValue(obj, value);
        }

        private static object GetPrivate(object obj, string field)
        {
            FieldInfo f = obj.GetType().GetField(field,
                BindingFlags.Instance | BindingFlags.NonPublic);
            return f?.GetValue(obj);
        }

        private void SetStick(Vector2 value)
        {
            if (_joystick == null) return;
            PropertyInfo p = typeof(TouchJoystick).GetProperty("Value");
            p?.GetSetMethod(true)?.Invoke(_joystick, new object[] { value });
        }

        // ---------- movement / aiming ----------

        private void FaceToward(Vector3 point)
        {
            Vector3 from = _player.transform.position;
            Vector3 d = point - from;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            _player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Camera cam = Camera.main;
            float camY = cam != null ? cam.transform.position.y : from.y + 1.6f;
            float horiz = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            float pitch = Mathf.Atan2(camY - point.y, Mathf.Max(0.1f, horiz))
                * Mathf.Rad2Deg;
            if (_fpsCam != null)
                SetPrivate(_fpsCam, "_pitch", Mathf.Clamp(pitch, -60f, 60f));
        }

        private IEnumerator WalkTo(string leg, params Vector3[] waypoints)
        {
            foreach (Vector3 wp in waypoints)
            {
                float deadline = Time.time + 45f;
                Vector3 lastPos = _player.transform.position;
                float stuckSince = Time.time;
                bool arrived = false;
                while (Time.time < deadline)
                {
                    Vector3 pos = _player.transform.position;
                    Vector3 d = wp - pos;
                    d.y = 0f;
                    if (d.magnitude < 0.45f) { arrived = true; break; }
                    FaceToward(wp);
                    SetStick(new Vector2(0f, 1f));
                    _input.SetRunHeld(true);
                    if (Vector3.Distance(pos, lastPos) > 0.15f)
                    {
                        lastPos = pos;
                        stuckSince = Time.time;
                    }
                    else if (Time.time - stuckSince > 4f)
                    {
                        // Blocked by scenery the steering cannot slide
                        // around: teleport this leg and say so.
                        Note($"leg '{leg}' stuck at {pos:F1}, teleported to {wp:F1}");
                        CharacterController cc =
                            _player.GetComponent<CharacterController>();
                        if (cc != null) cc.enabled = false;
                        _player.transform.position =
                            new Vector3(wp.x, Mathf.Max(pos.y, 1f), wp.z);
                        if (cc != null) cc.enabled = true;
                        arrived = true;
                        break;
                    }
                    yield return null;
                }
                SetStick(Vector2.zero);
                _input.SetRunHeld(false);
                Check("walk " + leg, arrived,
                    "pos " + _player.transform.position.ToString("F1"));
                yield return new WaitForSeconds(0.3f);
            }
        }

        private IEnumerator PressInteract(Vector3 aimPoint, int times,
            float gapSeconds = 0.35f)
        {
            for (int n = 0; n < times; n++)
            {
                FaceToward(aimPoint);
                yield return null;
                yield return null; // let interactor raycast update
                _input.OnInteractButton();
                yield return new WaitForSeconds(gapSeconds);
            }
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_outDir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSeconds(0.8f);
            bool ok = File.Exists(path) && new FileInfo(path).Length > 5000;
            Check("screenshot " + name, ok,
                ok ? new FileInfo(path).Length + " bytes" : "missing/small");
        }

        private IEnumerator WaitFor<T>(string what, float timeout,
            Action<T> assign) where T : UnityEngine.Object
        {
            float deadline = Time.time + timeout;
            T found = null;
            while (Time.time < deadline)
            {
                found = FindObjectOfType<T>();
                if (found != null) break;
                yield return new WaitForSeconds(0.25f);
            }
            Check("found " + what, found != null);
            assign?.Invoke(found);
        }

        // ---------- the tour ----------

        private IEnumerator Tour()
        {
            Log("tour start, out=" + _outDir);
            yield return new WaitForSeconds(1.5f);

            MainMenuController menu = null;
            yield return WaitFor<MainMenuController>("main menu", 20f,
                m => menu = m);
            yield return Shot("00-menu");
            if (menu == null) { Finish(); yield break; }
            menu.StartNewGame();

            yield return WaitFor<PlayerController>("player", 30f,
                p => _player = p);
            if (_player == null) { Finish(); yield break; }
            _input = _player.GetComponent<PlayerInputReader>();
            _inventory = _player.GetComponent<PlayerInventory>();
            _interactor = _player.GetComponent<PlayerInteractor>();
            _fpsCam = FindObjectOfType<FirstPersonCamera>();
            _joystick = FindObjectOfType<TouchJoystick>();
            ServiceRegistry.TryGet(out _wallet);
            Check("wallet service", _wallet != null);
            yield return new WaitForSeconds(2f);

            // Freeze the sky in morning daylight for comparable shots.
            DayNightCycle cycle = FindObjectOfType<DayNightCycle>();
            if (cycle != null) cycle.enabled = false;
            Log("balance at spawn: " + (_wallet?.Balance ?? -1) +
                " (daily reward may have landed)");
            yield return Shot("01-spawn-tutorial");

            Vector3 heapStand = new Vector3(-7.6f, 1f, -3f);
            Vector3 heapAim = new Vector3(-11f, 0.6f, -3f);
            Vector3 kioskStand = new Vector3(6f, 1f, -1.6f);
            Vector3 kioskAim = new Vector3(6f, 1.2f, -4f);

            // Collect at the main heap.
            yield return WalkTo("spawn->heap",
                new Vector3(-2f, 1f, 0f), heapStand);
            yield return PressInteract(heapAim, 12);
            Check("collect cans", _inventory.CarriedCount > 0,
                "bag " + _inventory.CarriedCount + "/" + _inventory.Capacity);
            yield return Shot("02-heap-collect");

            // Sell at the kiosk.
            long coinsBefore = _wallet.Balance;
            yield return WalkTo("heap->kiosk",
                new Vector3(-2f, 1f, -1f), new Vector3(3f, 1f, -1.6f),
                kioskStand);
            FaceToward(kioskAim);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("03-kiosk");
            yield return PressInteract(kioskAim, 1, 0.6f);
            Check("sell cans", _wallet.Balance > coinsBefore || _soldCans > 0,
                $"coins {coinsBefore}->{_wallet.Balance}, sold {_soldCans}");

            // Earn up to the cheapest upgrade (bag, 50) if the daily
            // reward + first sale did not already cover it.
            int trips = 0;
            while (_wallet.Balance < 50 && trips < 5)
            {
                trips++;
                yield return WalkTo("earn heap " + trips,
                    new Vector3(3f, 1f, -1.6f), new Vector3(-2f, 1f, -1f),
                    heapStand);
                yield return PressInteract(heapAim, 12);
                yield return WalkTo("earn kiosk " + trips,
                    new Vector3(-2f, 1f, -1f), new Vector3(3f, 1f, -1.6f),
                    kioskStand);
                yield return PressInteract(kioskAim, 1, 0.6f);
            }
            if (trips > 0)
                Note($"needed {trips} extra collect/sell trip(s) to afford " +
                     "first upgrade; balance " + _wallet.Balance);

            // Collect again and feed the sorter.
            yield return WalkTo("kiosk->heap",
                new Vector3(3f, 1f, -1.6f), new Vector3(-2f, 1f, -1f),
                heapStand);
            yield return PressInteract(heapAim, 12);
            Check("collect again", _inventory.CarriedCount > 0,
                "bag " + _inventory.CarriedCount);
            Vector3 sorterStand = new Vector3(-3.5f, 1f, -7.6f);
            Vector3 sorterAim = new Vector3(-3.5f, 1f, -10f);
            yield return WalkTo("heap->sorter",
                new Vector3(-5f, 1f, -5f), sorterStand);
            FaceToward(sorterAim);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("04-sorter-feed");
            long fedBefore = _fedCans;
            int bagBefore = _inventory.CarriedCount;
            yield return PressInteract(sorterAim, 1, 0.8f);
            Check("feed sorter", _fedCans > fedBefore ||
                  _inventory.CarriedCount < bagBefore,
                $"fed {_fedCans - fedBefore}, bag {bagBefore}->" +
                _inventory.CarriedCount);

            // Shop: open, buy bag capacity, close.
            ShopPanel shop = FindObjectOfType<ShopPanel>();
            Check("shop panel exists", shop != null);
            if (shop != null)
            {
                shop.Toggle();
                yield return new WaitForSeconds(0.6f);
                yield return Shot("05-shop");
                UpgradeService upgrades = null;
                ServiceRegistry.TryGet(out upgrades);
                int levelBefore = upgrades?.GetLevelById("bag_capacity") ?? -1;
                Button buy = FindShopBuyButton(shop, "bag_capacity");
                Check("shop buy button", buy != null && buy.interactable,
                    "balance " + _wallet.Balance);
                if (buy != null && buy.interactable)
                {
                    buy.onClick.Invoke();
                    yield return new WaitForSeconds(0.5f);
                    int levelAfter =
                        upgrades?.GetLevelById("bag_capacity") ?? -1;
                    Check("buy upgrade", levelAfter > levelBefore,
                        $"bag_capacity {levelBefore}->{levelAfter}, " +
                        "balance " + _wallet.Balance);
                    yield return Shot("06-shop-bought");
                }
                shop.Close();
                yield return new WaitForSeconds(0.4f);
            }

            // Machine upgrade panel at the washer.
            Vector3 washerStand = new Vector3(1.6f, 1f, -7.6f);
            Vector3 washerAim = new Vector3(1.6f, 1f, -10f);
            yield return WalkTo("sorter->washer", washerStand);
            yield return PressInteract(washerAim, 1, 0.8f);
            MachineUpgradePanel machinePanel =
                FindObjectOfType<MachineUpgradePanel>();
            Check("machine panel opens",
                machinePanel != null && machinePanel.IsOpen);
            yield return Shot("07-machine-panel");
            if (machinePanel != null) machinePanel.Close();
            yield return new WaitForSeconds(0.4f);

            // Factory line view.
            yield return WalkTo("washer->line view",
                new Vector3(8f, 1f, -5f));
            FaceToward(new Vector3(22f, 1.2f, -10f));
            yield return new WaitForSeconds(0.4f);
            yield return Shot("08-factory-line");

            // Monument view.
            yield return WalkTo("line->monument",
                new Vector3(0f, 1f, -2f), new Vector3(-1.5f, 1f, 3f));
            FaceToward(new Vector3(-5.5f, 2.2f, 3f));
            yield return new WaitForSeconds(0.4f);
            yield return Shot("09-monument");

            // North Yard locked gate.
            yield return WalkTo("monument->north gate",
                new Vector3(-7f, 1f, 0f), new Vector3(-7.8f, 1f, -5.5f));
            FaceToward(new Vector3(-10f, 1.4f, -7f));
            yield return new WaitForSeconds(0.4f);
            yield return Shot("10-north-gate-locked");

            // Stats panel.
            StatsPanel stats = FindObjectOfType<StatsPanel>();
            Check("stats panel exists", stats != null);
            if (stats != null)
            {
                stats.Toggle();
                yield return new WaitForSeconds(0.6f);
                yield return Shot("11-stats");
                stats.Close();
            }

            Finish();
        }

        private Button FindShopBuyButton(ShopPanel shop, string upgradeId)
        {
            var rows = GetPrivate(shop, "_rows") as System.Collections.IList;
            if (rows == null) return null;
            foreach (object row in rows)
            {
                Type t = row.GetType();
                var def = t.GetField("Definition")?.GetValue(row)
                    as UpgradeDefinition;
                if (def != null && def.upgradeId == upgradeId)
                    return t.GetField("BuyButton")?.GetValue(row) as Button;
            }
            return null;
        }

        private void Finish()
        {
            Log($"SUMMARY {_passed} passed, {_failed} failed, " +
                $"{_notes.Count} note(s)");
            try
            {
                File.WriteAllText(Path.Combine(_outDir, "sim-results.txt"),
                    _report.ToString());
            }
            catch (Exception ex)
            {
                Debug.LogError("[SIM] could not write results: " + ex.Message);
            }
            Application.Quit(_failed == 0 ? 0 : 2);
        }
    }
}
#endif
