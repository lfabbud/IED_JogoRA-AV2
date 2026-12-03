using UnityEngine;
using UnityEngine.UI;

// Estado dos pôsteres do menu de jogos, só para teste: o progresso salvo de verdade, ou todos desbloqueados, ou todos bloqueados.
public enum PosterTestState { ProgressoSalvo, TodosDesbloqueados, TodosBloqueados }

// Um pôster do menu de jogos.
// Fase encontrada: pôster da fase.
// Fase ainda não encontrada: versão alternativa do pôster (Poster Image Locked) ou, se não houver, o próprio pôster escurecido.
// O botão "jogar" não fica mais no pôster: é um botão fixo, controlado pelo Phase Carousel.
// Se o campo Poster Image ficar vazio, o script procura sozinho o objeto "Poster" (Image) dentro do prefab.
public class PosterSlot : MonoBehaviour
{
    public Image posterImage;

    [Header("Pôster bloqueado")]
    [Tooltip("Brilho do pôster escurecido quando a fase não foi encontrada e não há Poster Image Locked. 0 = preto, 1 = sem escurecer.")]
    [Range(0f, 1f)] public float lockedBrightness = 0.3f;

    LevelConfig level;
    PosterTestState state = PosterTestState.ProgressoSalvo;
    bool flipped;

    // A fase deste pôster.
    public LevelConfig Level { get { return level; } }

    // Verdadeiro se este pôster está bloqueado agora (já considerando o teste).
    public bool IsLocked { get { return level != null && !IsUnlocked(); } }

    public void Setup(LevelConfig level, PosterTestState state = PosterTestState.ProgressoSalvo)
    {
        this.level = level;
        this.state = state;
        flipped = false;
        FindParts();
        Refresh();
    }

    // Muda o estado de teste e devolve o pôster ao estado que o teste global manda.
    public void Apply(PosterTestState state)
    {
        this.state = state;
        flipped = false;
        Refresh();
    }

    // Teste: liga e desliga o estado bloqueado só deste pôster.
    public void Flip()
    {
        flipped = !flipped;
        Refresh();
    }

    void FindParts()
    {
        if (posterImage == null)
        {
            var p = transform.Find("Poster");
            if (p != null) posterImage = p.GetComponent<Image>();
        }
    }

    bool IsUnlocked()
    {
        bool unlocked;
        if (state == PosterTestState.TodosDesbloqueados) unlocked = true;
        else if (state == PosterTestState.TodosBloqueados) unlocked = false;
        else unlocked = SaveSystem.IsUnlocked(level);
        return flipped ? !unlocked : unlocked;
    }

    void Refresh()
    {
        if (level == null) return;
        bool unlocked = IsUnlocked();

        if (posterImage)
        {
            Sprite sprite;
            Color color = Color.white;
            if (unlocked) sprite = level.posterImage;
            else if (level.posterImageLocked != null) sprite = level.posterImageLocked;
            else
            {
                sprite = level.posterImage;
                float b = lockedBrightness;
                color = new Color(b, b, b, 1f);
            }
            posterImage.sprite = sprite;
            posterImage.preserveAspect = true;
            posterImage.enabled = sprite != null;
            posterImage.color = color;
        }
    }
}
