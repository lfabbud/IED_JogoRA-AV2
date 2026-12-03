using UnityEngine.SceneManagement;

// Navegação entre as três cenas, com fade (ScreenFade). Os nomes das cenas precisam ser exatamente estes
// (e as três precisam estar em File > Build Profiles, na ordem: Menu, Scanner, Jogo).
public static class Nav
{
    public const string MenuScene = "SCN_1.Menu";
    public const string ScannerScene = "SCN_2.Scanner";
    public const string GameScene = "SCN_3.Jogo";

    public static void LoadMenu()
    {
        ScreenFade.LoadScene(MenuScene);
    }

    // Volta ao menu escurecendo até o preto; o menu abre saindo do preto (Menu Controller > Start Fade Seconds).
    // Usado pelo "sair" da pausa e pelo "voltar" da tela do cupom.
    public static void LoadMenuBlack()
    {
        ScreenFade.LoadSceneBlack(MenuScene);
    }

    // Abre o Menu já no menu de jogos (usado pelo "Fases" da tela de Game Over).
    public static void LoadMenuPhases()
    {
        GameSession.OpenPhasesOnMenu = true;
        ScreenFade.LoadScene(MenuScene);
    }

    public static void LoadScanner()
    {
        ScreenFade.LoadScene(ScannerScene);
    }

    public static void LoadGame(LevelConfig level)
    {
        GameSession.SelectedLevel = level;
        ScreenFade.LoadScene(GameScene);
    }
}
