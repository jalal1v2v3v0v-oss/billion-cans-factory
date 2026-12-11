using BillionCansFactory.Cans;
using BillionCansFactory.Economy;
using BillionCansFactory.Progression;
using BillionCansFactory.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace BillionCansFactory.Core
{
    /// <summary>
    /// Entry point of the game. Lives in scene 00_Bootstrap, creates and
    /// registers all core services exactly once, then loads the main menu.
    /// No gameplay logic lives here; this class only wires services.
    ///
    /// Scene order (see Assets/_Project/Scenes):
    ///   00_Bootstrap -> 01_MainMenu -> 02_Gameplay (+ 03_TestLab for devs)
    /// </summary>
    public class GameBootstrapper : MonoBehaviour
    {
        [Header("Startup")]
        [SerializeField] private string mainMenuSceneName = "01_MainMenu";
        [SerializeField] private bool loadMainMenuOnStart = true;

        [Header("Defaults (from production guide, section 3)")]
        [SerializeField] private long startingBalance = 0;
        [SerializeField] private long startingTotalGenerated = 1_000_000_000L; // the billion-can pile

        private GameState _state = GameState.Boot;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            GameSettings.LoadFromPlayerPrefs();
            GameSettings.ApplyFps();
            RegisterServices();
            EnsureEventSystem();
            SetState(GameState.Boot);
        }

        /// <summary>
        /// Creates the UI EventSystem (with the new Input System's UI module)
        /// if the game has none yet, and keeps it alive across scene loads.
        /// Without it, no UI button in any scene receives touches — the main
        /// menu rendered fine in build #8 but New Game / Continue / Settings
        /// were all dead. GameplayBootstrap has the same guard for the
        /// gameplay scene; this one covers the menu (and any scene entered
        /// without the bootstrap).
        /// </summary>
        public static void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
            DontDestroyOnLoad(go);
        }

        private void Start()
        {
            if (loadMainMenuOnStart)
                SceneManager.LoadScene(mainMenuSceneName);
        }

        private void RegisterServices()
        {
            // Counters first: everything else reports into them.
            var counter = new CanCounterService(startingTotalGenerated);
            ServiceRegistry.Register(counter);

            var wallet = new Wallet(startingBalance);
            ServiceRegistry.Register(wallet);

            ServiceRegistry.Register(new EconomyService(wallet, counter));
            ServiceRegistry.Register(new UpgradeService(wallet));
            ServiceRegistry.Register(new MissionService());
            ServiceRegistry.Register(new UnlockService());
            ServiceRegistry.Register(new SaveService());
        }

        public void SetState(GameState newState)
        {
            if (_state == newState) return;
            _state = newState;
            GameEvents.RaiseGameStateChanged(newState);
        }

        public GameState CurrentState => _state;
    }
}
