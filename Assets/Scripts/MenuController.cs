using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Cena 1 (SCN_1.Menu): menu com "sair" (recarrega o menu), "novos jogos" (vai ao scanner) e "menu de jogos" (pôsteres para deslizar).
public class MenuController : MonoBehaviour, IPhasePreview
{
    public LevelCatalog catalog;
    public LevelThemeApplier theme;
    public UiScreens ui;

    [Header("Telas")]
    public GameObject mainScreen;
    public GameObject gamesScreen;

    [Header("Botões do menu")]
    public Button exitButton;
    public Button newGamesButton;
    public Button gamesMenuButton;

    [Header("Menu de jogos")]
    public PhaseCarousel carousel;
    public Button gamesBackButton;

    [Header("Testes (desligue antes do build final)")]
    public bool unlockAllForTesting;
    [Tooltip("Zera o progresso salvo (todas as fases ficam bloqueadas) uma única vez: na primeira vez que o menu abre desde que o Play começou. Voltando ao menu depois, o que foi desbloqueado continua valendo.")]
    public bool resetProgressOnStart;
    [Tooltip("Só visual, não altera o progresso salvo. Em Play muda na hora; sem Play, atualiza a pré-visualização na Scene.")]
    public PosterTestState posterState = PosterTestState.ProgressoSalvo;
    [Tooltip("Mostra, na tela do menu de jogos, o checkbox 'Pôster bloqueado (teste)': liga e desliga o estado bloqueado só do pôster que está na janela. Criado por script; não altera o progresso salvo.")]
    public bool showPosterTestButton;

    PosterTestToggle posterToggle;

    // Vale enquanto o Play está ligado: o reset do progresso acontece uma vez só.
    static bool progressResetDone;
    static bool startFadeDone;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetFlag()
    {
        progressResetDone = false;
        startFadeDone = false;
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this && carousel != null && gameObject.scene.IsValid()) carousel.SetTest(posterState);
        };
    }
#endif

    // Checkbox de teste (global): marcado = todos os pôsteres bloqueados; desmarcado = todos desbloqueados.
    // Ele guarda o estado enquanto os pôsteres passam; só muda quando você toca nele (ou muda Poster State no Inspector).
    bool toggleMark;
    bool toggleReady;
    PosterTestState toggleState;

    // Mostra o checkbox de teste só na tela do menu de jogos.
    void Update()
    {
        if (!showPosterTestButton || carousel == null)
        {
            if (posterToggle != null) posterToggle.SetVisible(false);
            return;
        }
        if (posterToggle == null)
        {
            posterToggle = gameObject.AddComponent<PosterTestToggle>();
            posterToggle.Toggled += OnPosterToggle;
        }
        bool visible = gamesScreen != null && gamesScreen.activeInHierarchy;
        posterToggle.SetVisible(visible);
        if (!visible) return;

        if (!toggleReady || toggleState != posterState)
        {
            toggleReady = true;
            toggleState = posterState;
            if (posterState == PosterTestState.TodosBloqueados) toggleMark = true;
            else if (posterState == PosterTestState.TodosDesbloqueados) toggleMark = false;
            else
            {
                var s = carousel.CurrentSlot();
                toggleMark = s != null && s.IsLocked;
            }
        }
        posterToggle.SetMark(toggleMark);
    }

    void OnPosterToggle()
    {
        toggleMark = !toggleMark;
        posterState = toggleMark ? PosterTestState.TodosBloqueados : PosterTestState.TodosDesbloqueados;
        toggleState = posterState;
        if (carousel != null) carousel.SetTest(posterState);
    }

    void Start()
    {
        var settings = catalog.settings;
        OrientationLayout.FollowDevice = settings != null && settings.followDeviceOrientation;
        ScreenFade.Configure(settings);
        if (settings != null) Sfx.Volume = settings.soundVolumes.masterGeral;
        if (settings != null) Sfx.HookButtons(settings.sfxButton, null, settings.soundVolumes.button, new Button[] { newGamesButton, gamesMenuButton, carousel != null ? carousel.playButton : null });
        if (settings != null)
        {
            Sfx.HookSpecific(newGamesButton, settings.sfxNewGames, settings.soundVolumes.newGames);
            Sfx.HookSpecific(gamesMenuButton, settings.sfxGamesMenu, settings.soundVolumes.gamesMenu);
        }
        if (settings != null) MusicPlayer.Play(settings.musicOpening, settings.soundVolumes.masterGeral * settings.soundVolumes.music, settings.musicFadeInSeconds, settings.musicFadeOutSeconds);
        if (theme != null) theme.ApplyNeutral(catalog);

        // Entrada: saída do preto quando o menu é a primeira cena do app (uma vez) ou quando se volta por "sair"/"voltar" (fade para o preto).
        float entryFade = 0f;
        if (ScreenFade.BlackPending || (!startFadeDone && ScreenFade.FirstScene == Nav.MenuScene))
        {
            entryFade = ScreenFade.BlackPending ? ScreenFade.BlackIn : ScreenFade.AppStartIn;
            ScreenFade.FadeFromBlack(entryFade);
        }
        startFadeDone = true;

        if (resetProgressOnStart && !progressResetDone)
        {
            progressResetDone = true;
            SaveSystem.ResetAll(catalog);
        }
        if (unlockAllForTesting)
        {
            foreach (var l in catalog.levels)
            {
                if (l != null) SaveSystem.Unlock(l);
            }
        }

        if (carousel != null) carousel.SetTest(posterState);

        if (exitButton) exitButton.onClick.AddListener(Nav.LoadMenu);
        if (newGamesButton) newGamesButton.onClick.AddListener(Nav.LoadScanner);
        if (gamesMenuButton) gamesMenuButton.onClick.AddListener(OpenGames);
        if (gamesBackButton) gamesBackButton.onClick.AddListener(() => ShowMainScreen(ScreenFade.ScreenOut + ScreenFade.ScreenIn));

        if (GameSession.OpenPhasesOnMenu)
        {
            GameSession.OpenPhasesOnMenu = false;
            OpenGames();
        }
        else
        {
            ShowMainScreen(Mathf.Max(ScreenFade.SceneIn, entryFade));
        }
    }

    Coroutine mainMenuSound;

    // Tela do menu principal: toca o Sfx Main Menu toda vez que ela aparece, depois de "fadeWait" segundos (o fade da tela)
    // mais Main Menu Sound Delay Seconds (Game Settings).
    void ShowMainScreen(float fadeWait)
    {
        ui.Show(mainScreen);
        var settings = catalog != null ? catalog.settings : null;
        if (settings == null || settings.sfxMainMenu == null) return;
        if (mainMenuSound != null) StopCoroutine(mainMenuSound);
        mainMenuSound = StartCoroutine(PlayMainMenuSound(Mathf.Max(0f, fadeWait) + settings.mainMenuSoundDelaySeconds, settings));
    }

    IEnumerator PlayMainMenuSound(float wait, GameSettings settings)
    {
        if (wait > 0f) yield return new WaitForSecondsRealtime(wait);
        Sfx.Play(settings.sfxMainMenu, settings.soundVolumes.mainMenu);
        mainMenuSound = null;
    }

    // Pré-visualização na Scene: os pôsteres do menu de jogos (com o progresso salvo). A tela continua como está na Hierarchy.
    public void ApplyPreview(LevelConfig level)
    {
        if (Application.isPlaying) return;
        if (carousel != null) carousel.SetTest(posterState);
    }

    public void ClearPreview()
    {
        if (Application.isPlaying) return;
        if (carousel != null) carousel.ClearPreview();
    }

    void OpenGames()
    {
        if (carousel != null) carousel.Open(GameSession.SelectedLevel);
        ui.Show(gamesScreen);
    }
}
