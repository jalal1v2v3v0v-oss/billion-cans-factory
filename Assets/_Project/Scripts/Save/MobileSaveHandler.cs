using System;
using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.Save
{
    /// <summary>
    /// Mobile-only auto-save (mobile-only guide, "دورة حياة التطبيق
    /// والحفظ"): the game must auto-save at safe points AND when the
    /// app goes to the background or loses focus (call, notification,
    /// home button) — without heavy write operations on the main thread.
    ///
    /// The save itself is one small JSON file (SaveService: temp file,
    /// then replace + backup), so a background save is a short write,
    /// not a heavy operation. This handler only triggers it; it does
    /// not build the save data.
    ///
    /// WIRING (Phase B): whoever owns the live game state (Gameplay
    /// scene) must set SaveDataProvider, e.g. in GameBootstrapper or
    /// the gameplay root:
    ///   MobileSaveHandler handler = ...;
    ///   handler.SaveDataProvider = () => BuildCurrentSaveData();
    /// Until the provider is set, background saves are skipped and a
    /// warning is logged once — the game must never crash for it.
    /// </summary>
    public class MobileSaveHandler : MonoBehaviour
    {
        /// <summary>Builds a snapshot of the current game state to save.</summary>
        public Func<SaveData> SaveDataProvider { get; set; }

        private SaveService _saveService;
        private bool _saving;
        private bool _warnedNoProvider;

        private void Awake()
        {
            _saveService = ServiceRegistry.Get<SaveService>();
            if (_saveService == null)
                _saveService = new SaveService();
        }

        /// <summary>Called by Unity when the app is backgrounded (mobile).</summary>
        private void OnApplicationPause(bool paused)
        {
            if (paused) TryAutoSave("backgrounded");
        }

        /// <summary>Called by Unity when the app loses focus (call, notification).</summary>
        private void OnApplicationFocus(bool focused)
        {
            if (!focused) TryAutoSave("focus lost");
        }

        /// <summary>Also callable from checkpoints: purchase, sale, zone unlock.</summary>
        public bool TryAutoSave(string reason)
        {
            if (_saving) return false;
            if (SaveDataProvider == null)
            {
                if (!_warnedNoProvider)
                {
                    _warnedNoProvider = true;
                    Debug.LogWarning("[MobileSaveHandler] No SaveDataProvider set; " +
                        "auto-save skipped. Wire it in Phase B (see file header).");
                }
                return false;
            }
            _saving = true;
            try
            {
                SaveData data = SaveDataProvider();
                if (data == null) return false;
                bool ok = _saveService.Save(data);
                if (!ok) Debug.LogError("[MobileSaveHandler] Auto-save failed (" + reason + ").");
                return ok;
            }
            finally
            {
                _saving = false;
            }
        }
    }
}
