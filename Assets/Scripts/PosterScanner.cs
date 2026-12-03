using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// Cena 2: a cena abre na tela do scanner, com o texto de instrução e o botão "Entendi".
// Ao tocar em "Entendi", a instrução some, aparece no centro da tela a imagem e o texto de "procurando" e a câmera passa a ler os posters (Reference Image Library).
// Cada poster reconhecido desbloqueia a fase, mostra os elementos 3D saindo do poster e o aviso de fase desbloqueada, que faz o "procurando" sumir.
// O botão de voltar (X) fica visível o tempo todo e leva ao menu principal.
public class PosterScanner : MonoBehaviour, IPhasePreview
{
    public LevelCatalog catalog;
    public ARTrackedImageManager imageManager;
    public UiScreens ui;
    public LevelThemeApplier theme;
    public GameObject scanScreen;
    public Button backButton;

    [Header("Instrução (primeira coisa da cena)")]
    [Tooltip("Texto de instrução. O texto é o que estiver escrito na cena; o script não o altera.")]
    public TMP_Text hintText;
    [Tooltip("Botão \"Entendi\": esconde a instrução e liga a busca de posters.")]
    public Button understoodButton;

    [Header("Procurando (centro da tela)")]
    public GameObject searchingGroup;
    [Tooltip("Duração de um ciclo completo do pisca em fade (sumir e voltar), em segundos. 0 = não pisca.")]
    [Min(0f)] public float blinkSeconds = 1.2f;
    [Tooltip("Opacidade mais baixa do pisca (0 = some por completo, 1 = não some).")]
    [Range(0f, 1f)] public float blinkAlphaMin = 0.25f;
    [Tooltip("Opacidade mais alta do pisca.")]
    [Range(0f, 1f)] public float blinkAlphaMax = 1f;

    [Header("Teste (desligue antes do build final)")]
    [Tooltip("Mostra, na tela do scanner (depois do \"Entendi\"), uma caixa para cada fase: tocar nela simula que o pôster foi encontrado. Criada por script; desbloqueia a fase de verdade.")]
    public bool showPosterSimulator;

    [Header("Aviso de fase desbloqueada")]
    public GameObject unlockedBanner;
    public TMP_Text unlockedTitleText;
    public Image unlockedLogo;
    public Button playUnlockedButton;

    // Nome do objeto de texto (na cena) que recebe a segunda mensagem do aviso, vinda do Level Config.
    const string PlayMessageObjectName = "ScannerPlayMessage";

    readonly Dictionary<TrackableId, GameObject> spawned = new Dictionary<TrackableId, GameObject>();
    readonly HashSet<TrackableId> tracking = new HashSet<TrackableId>();
    LevelConfig lastLevel;
    bool scanning;
    bool bannerShown;
    PosterFoundTest simulator;
    Coroutine sonar;
    CanvasGroup searchingCanvasGroup;
    float blinkStart;
    bool blinkWasOn;
    float revealTime;

    void Start()
    {
        OrientationLayout.FollowDevice = catalog.settings != null && catalog.settings.followDeviceOrientation;
        ScreenFade.Configure(catalog.settings);
        if (catalog.settings != null) Sfx.Volume = catalog.settings.soundVolumes.masterGeral;
        if (catalog.settings != null)
        {
            Sfx.HookButtons(catalog.settings.sfxButton, null, catalog.settings.soundVolumes.button, new Button[] { playUnlockedButton });
            Sfx.HookSpecific(playUnlockedButton, catalog.settings.sfxPlayGame, catalog.settings.soundVolumes.playGame);
            // A trilha continua (ou começa) no volume normal na instrução; abaixa depois do "Entendi".
            var gs = catalog.settings;
            MusicPlayer.Play(gs.musicOpening, gs.soundVolumes.masterGeral * gs.soundVolumes.music, gs.musicFadeInSeconds, gs.musicFadeOutSeconds);
        }
        if (theme != null) theme.ApplyNeutral(catalog);
        imageManager.enabled = false;
        imageManager.trackablesChanged.AddListener(OnTrackablesChanged);

        backButton.onClick.AddListener(Nav.LoadMenu);
        playUnlockedButton.onClick.AddListener(() =>
        {
            if (lastLevel != null) Nav.LoadGame(lastLevel);
        });
        if (understoodButton) understoodButton.onClick.AddListener(StartScanning);

        if (showPosterSimulator && catalog.levels != null)
        {
            simulator = gameObject.AddComponent<PosterFoundTest>();
            simulator.Build(catalog.levels);
            simulator.Found += SimulateFound;
        }

        // Primeira coisa da cena: a instrução e o botão "Entendi". A busca só liga depois do "Entendi".
        ui.Show(scanScreen);
        ScreenFade.SetActiveNow(unlockedBanner, false);
        if (hintText) ScreenFade.SetActiveNow(hintText.gameObject, true);
        if (understoodButton) ScreenFade.SetActiveNow(understoodButton.gameObject, true);
        if (understoodButton == null) StartScanning();
        else UpdateSearching();
    }

    void OnDestroy()
    {
        if (imageManager != null) imageManager.trackablesChanged.RemoveListener(OnTrackablesChanged);
    }

    void StartScanning()
    {
        if (scanning) return;
        scanning = true;
        bannerShown = false;
        // A instrução e o "Entendi" saem em fade (Button Fade Seconds); só depois o "Procurando" entra.
        if (hintText) ScreenFade.ShowButton(hintText.gameObject, false);
        if (understoodButton) ScreenFade.ShowButton(understoodButton.gameObject, false);
        revealTime = Time.unscaledTime + (understoodButton != null || hintText != null ? ScreenFade.ButtonSeconds : 0f);
        imageManager.enabled = true;
        if (catalog.settings != null) MusicPlayer.Duck(catalog.settings.musicSearchVolume, catalog.settings.musicFadeOutSeconds);
        UpdateSearching();
        if (sonar == null) sonar = StartCoroutine(SonarLoop());
    }

    // Pisca em fade do grupo "Procurando" enquanto ele está visível. O Canvas Group é criado por este script.
    // Simulação de teste: reage como ao reconhecer o pôster da fase.
    void SimulateFound(LevelConfig level)
    {
        if (!scanning || level == null) return;
        OnPosterFound(level);
    }

    void Update()
    {
        if (simulator != null) simulator.SetVisible(scanning);
        if (!searchingGroup) return;
        UpdateSearching();
        bool on = searchingGroup.activeInHierarchy;
        if (!on) { blinkWasOn = false; return; }
        if (searchingCanvasGroup == null)
        {
            searchingCanvasGroup = searchingGroup.GetComponent<CanvasGroup>();
            if (searchingCanvasGroup == null) searchingCanvasGroup = searchingGroup.AddComponent<CanvasGroup>();
        }
        if (!blinkWasOn) { blinkWasOn = true; blinkStart = Time.unscaledTime; }
        float hi = Mathf.Max(blinkAlphaMin, blinkAlphaMax);
        float lo = Mathf.Min(blinkAlphaMin, blinkAlphaMax);
        // Entrada em fade (Button Fade Seconds), multiplicada pelo pisca.
        float fadeIn = 1f;
        float fadeDur = ScreenFade.ButtonSeconds;
        if (fadeDur > 0f)
        {
            fadeIn = Mathf.Clamp01((Time.unscaledTime - blinkStart) / fadeDur);
            fadeIn = fadeIn * fadeIn * (3f - 2f * fadeIn);
        }
        if (blinkSeconds <= 0.01f || hi - lo < 0.001f) { searchingCanvasGroup.alpha = hi * fadeIn; return; }
        float k = 0.5f + 0.5f * Mathf.Cos((Time.unscaledTime - blinkStart) * 2f * Mathf.PI / blinkSeconds);
        searchingCanvasGroup.alpha = Mathf.Lerp(lo, hi, k) * fadeIn;
    }

    bool IsSearching()
    {
        return scanning && tracking.Count == 0 && !bannerShown;
    }

    void UpdateSearching()
    {
        if (!searchingGroup) return;
        bool want = IsSearching() && Time.unscaledTime >= revealTime;
        if (searchingGroup.activeSelf != want) searchingGroup.SetActive(want);
    }

    // Ping de sonar a cada "Sonar Interval Seconds" (GameSettings), só enquanto procura um pôster.
    IEnumerator SonarLoop()
    {
        while (true)
        {
            var s = catalog.settings;
            if (s == null) yield break;
            if (IsSearching()) Sfx.Play(s.sfxSonar, s.soundVolumes.sonar);
            yield return new WaitForSecondsRealtime(Mathf.Max(0.2f, s.sonarIntervalSeconds));
        }
    }

    void OnTrackablesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
    {
        foreach (var image in args.added) Handle(image);
        foreach (var image in args.updated) Handle(image);
        foreach (var removed in args.removed)
        {
            GameObject go;
            if (spawned.TryGetValue(removed.Key, out go))
            {
                if (go != null) Destroy(go);
                spawned.Remove(removed.Key);
            }
            tracking.Remove(removed.Key);
        }
        UpdateSearching();
    }

    void Handle(ARTrackedImage image)
    {
        var level = catalog.FindByPoster(image.referenceImage.name);
        if (level == null) return;

        bool isTracking = image.trackingState == TrackingState.Tracking;
        if (isTracking) tracking.Add(image.trackableId);
        else tracking.Remove(image.trackableId);

        GameObject go;
        if (isTracking && !spawned.TryGetValue(image.trackableId, out go))
        {
            OnPosterFound(level);
            go = level.posterUnlockPrefab != null ? Instantiate(level.posterUnlockPrefab, image.transform) : new GameObject("PosterVazio");
            if (level.posterUnlockPrefab == null) go.transform.SetParent(image.transform, false);
            spawned[image.trackableId] = go;
        }

        if (spawned.TryGetValue(image.trackableId, out go) && go != null)
            go.SetActive(isTracking);
    }

    // Pré-visualização na Scene: título e logo da fase desbloqueada. O banner continua como está na Hierarchy.
    public void ApplyPreview(LevelConfig level)
    {
        if (Application.isPlaying || level == null) return;
        if (unlockedTitleText) unlockedTitleText.text = level.Format(level.scannerUnlockedMessage, 0, 0);
        LevelThemeApplier.SetText(gameObject.scene, PlayMessageObjectName, level.Format(level.scannerPlayMessage, 0, 0));
        if (unlockedLogo)
        {
            unlockedLogo.sprite = level.brandLogo;
            unlockedLogo.preserveAspect = true;
            unlockedLogo.enabled = level.brandLogo != null;
        }
    }

    public void ClearPreview() { }

    void OnPosterFound(LevelConfig level)
    {
        bool firstTime = !SaveSystem.IsUnlocked(level);
        if (firstTime)
        {
            SaveSystem.Unlock(level);
            Sfx.Play(catalog.settings.sfxUnlock, catalog.settings.soundVolumes.unlock);
        }
        Sfx.Play(catalog.settings.sfxPosterFound, catalog.settings.soundVolumes.posterFound);
        lastLevel = level;
        unlockedTitleText.text = level.Format(firstTime ? level.scannerUnlockedMessage : level.scannerRevisitMessage, 0, 0);
        LevelThemeApplier.SetText(gameObject.scene, PlayMessageObjectName, level.Format(level.scannerPlayMessage, 0, 0));
        if (unlockedLogo)
        {
            unlockedLogo.sprite = level.brandLogo;
            unlockedLogo.preserveAspect = true;
            unlockedLogo.enabled = level.brandLogo != null;
        }
        bannerShown = true;
        MusicPlayer.Duck(1f, catalog.settings.musicFadeInSeconds);
        ScreenFade.SetActive(unlockedBanner, true);
        UpdateSearching();
    }
}
