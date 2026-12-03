using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Cena 0 (SCN_0.Abertura): splash da instituição ("IED apresenta"), depois a tela do logo do jogo com "Vamos jogar!".
// Sem câmera. O botão leva ao Menu (SCN_1.Menu).
// As duas telas precisam estar na lista Screens do Ui Screens, com fade entre elas.
public class SplashSequence : MonoBehaviour
{
    // Vale enquanto o app está aberto: depois da primeira abertura, a cena vai direto à tela do logo.
    public static bool OpeningSeen;

    public LevelCatalog catalog;
    public UiScreens ui;
    [Tooltip("Opcional: pinta a tela do logo com o tema neutro (cores e logo do Level Catalog).")]
    public LevelThemeApplier theme;
    public GameObject splashScreen;
    public GameObject titleScreen;
    public Button playButton;

    [Header("Tempos")]
    [Tooltip("Segundos que a splash da instituição fica na tela, sem contar o fade.")]
    [Min(0f)] public float splashSeconds = 2.5f;
    [Tooltip("Fade entre as telas da abertura, em segundos. -1 = usa os tempos de Game Settings > Fades.")]
    public float fadeSeconds = -1f;
    [Tooltip("Marcado: a splash da instituição passa toda vez que a cena abre. Desmarcado: só na primeira vez em que o app abre; ao voltar do menu, vai direto à tela do logo.")]
    public bool alwaysPlaySplash = false;

    void Start()
    {
        var settings = catalog != null ? catalog.settings : null;
        OrientationLayout.FollowDevice = settings != null && settings.followDeviceOrientation;
        ScreenFade.Configure(settings);
        if (fadeSeconds >= 0f)
        {
            ScreenFade.SceneIn = fadeSeconds;
            ScreenFade.ScreenOut = fadeSeconds;
            ScreenFade.ScreenIn = fadeSeconds;
        }
        if (settings != null)
        {
            Sfx.Volume = settings.soundVolumes.masterGeral;
            Sfx.HookButtons(settings.sfxButton, null, settings.soundVolumes.button);
            MusicPlayer.Play(settings.musicOpening, settings.soundVolumes.masterGeral * settings.soundVolumes.music, settings.musicFadeInSeconds, settings.musicFadeOutSeconds);
        }
        if (theme != null && catalog != null) theme.ApplyNeutral(catalog);

        if (playButton) playButton.onClick.AddListener(Nav.LoadMenu);

        if (OpeningSeen && !alwaysPlaySplash)
        {
            ui.Show(titleScreen);
            return;
        }
        StartCoroutine(Play());
    }

    IEnumerator Play()
    {
        ui.Show(splashScreen);
        yield return new WaitForSecondsRealtime(ScreenFade.SceneIn + splashSeconds);
        ui.Show(titleScreen);
        OpeningSeen = true;
    }
}
