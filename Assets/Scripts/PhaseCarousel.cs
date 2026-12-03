using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Menu de jogos: um pôster por vez, que desliza para a direita e para a esquerda (arrastar com o dedo ou botões "<" e ">").
// O carrossel é contínuo: depois do último pôster vem o primeiro, e antes do primeiro vem o último.
// Fica no objeto da janela do carrossel (o "viewport"). Esse objeto recebe sozinho uma Image transparente (para receber o toque)
// e um Rect Mask 2D (para cortar o que passa da janela). Os pôsteres são criados dentro de um objeto "Conteudo", criado por este script.
// Cada pôster ocupa a janela inteira; o tamanho e a posição do pôster dentro dela vêm do prefab do PosterSlot.
// O botão "jogar" é um só e fica parado (fora da janela): aparece com fade quando o pôster da janela está desbloqueado e some com fade quando está bloqueado.
[RequireComponent(typeof(Image))]
[RequireComponent(typeof(RectMask2D))]
public class PhaseCarousel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public LevelCatalog catalog;
    [Tooltip("Prefab de um pôster (com o script Poster Slot).")]
    public PosterSlot slidePrefab;
    public Button previousButton;
    public Button nextButton;

    [Header("Botão jogar (fixo)")]
    [Tooltip("Botão \"jogar\" que fica parado na tela, fora da janela do carrossel. Abre a fase do pôster que está na janela.")]
    public Button playButton;

    [Header("Movimento")]
    [Tooltip("Duração da animação de deslizar para o pôster seguinte ou anterior.")]
    [Min(0.05f)] public float slideSeconds = 0.35f;
    [Tooltip("Quanto do pôster precisa ser arrastado, em fração da largura da janela, para passar ao seguinte ao soltar.")]
    [Range(0.05f, 0.5f)] public float swipeFraction = 0.2f;
    [Tooltip("Velocidade do arrasto (unidades por segundo) a partir da qual um gesto rápido já passa ao seguinte, mesmo com pouco arrasto.")]
    [Min(100f)] public float flickSpeed = 900f;

    const string ContentName = "Conteudo";
    const string PreviewPrefix = "[Pré-visualização] ";

    RectTransform viewport;
    RectTransform content;
    readonly List<RectTransform> slides = new List<RectTransform>();
    readonly List<PosterSlot> slots = new List<PosterSlot>();
    PosterTestState testState = PosterTestState.ProgressoSalvo;

    // Posição contínua do carrossel, em larguras de pôster: 0 = primeiro pôster centrado, 1 = segundo, e assim por diante.
    float pos;
    // Destino da animação em andamento (para tocar nos botões em sequência).
    float targetPos;
    Coroutine anim;
    Vector2 lastSize;
    CanvasGroup playGroup;

    bool dragging;
    float dragStartLocalX;
    float dragStartPos;
    float lastLocalX;
    float lastTime;
    float velocity;

    void Reset()
    {
        var img = GetComponent<Image>();
        if (img != null) img.color = new Color(1f, 1f, 1f, 0f);
    }

    void Awake()
    {
        viewport = (RectTransform)transform;
        if (previousButton) previousButton.onClick.AddListener(() => Step(-1));
        if (nextButton) nextButton.onClick.AddListener(() => Step(1));
        if (playButton)
        {
            playButton.onClick.AddListener(PlayCurrent);
            playGroup = playButton.GetComponent<CanvasGroup>();
            if (playGroup == null) playGroup = playButton.gameObject.AddComponent<CanvasGroup>();
            playGroup.alpha = 0f;
            playGroup.interactable = false;
            playGroup.blocksRaycasts = false;
        }
    }

    // Se a tela do carrossel foi montada enquanto estava desligada, o botão "jogar" é ajustado quando ela liga.
    void OnEnable()
    {
        UpdatePlayButton();
    }

    void LateUpdate()
    {
        if (viewport == null || content == null || slides.Count == 0 || dragging) return;
        if (viewport.rect.size != lastSize && anim == null) Relayout();
    }

    // ---------- montar ----------

    // Cria os pôsteres de todas as fases do catálogo e abre no da fase indicada (ou no primeiro).
    public void Open(LevelConfig startAt)
    {
        Build(startAt);
    }

    void Build(LevelConfig startAt)
    {
        if (viewport == null) viewport = (RectTransform)transform;
        EnsureContent();
        Clear();
        if (catalog == null || catalog.levels == null || slidePrefab == null) return;

        int start = 0;
        foreach (var l in catalog.levels)
        {
            if (l == null) continue;
            if (l == startAt) start = slides.Count;
            var slot = Instantiate(slidePrefab, content);
            slot.gameObject.name = "Poster_" + l.displayName;
            slot.Setup(l, testState);
            slides.Add((RectTransform)slot.transform);
            slots.Add(slot);
        }
        pos = Mathf.Clamp(start, 0, Mathf.Max(0, slides.Count - 1));
        targetPos = pos;
        Relayout();
    }

    void EnsureContent()
    {
        if (content != null) return;
        var found = transform.Find(ContentName);
        if (found != null) content = (RectTransform)found;
        else
        {
            var go = new GameObject(ContentName, typeof(RectTransform));
            content = (RectTransform)go.transform;
            content.SetParent(transform, false);
            if (!Application.isPlaying) PhasePreview.MarkTemporary(go);
        }
    }

    // Teste: estado dos pôsteres (progresso salvo, todos desbloqueados ou todos bloqueados).
    // Em Play, atualiza os pôsteres na hora; sem Play, refaz a pré-visualização na Scene.
    public void SetTest(PosterTestState state)
    {
        testState = state;
        if (Application.isPlaying)
        {
            foreach (var s in slots)
            {
                if (s != null) s.Apply(testState);
            }
            UpdatePlayButton();
        }
        else
        {
            ApplyPreview();
        }
    }

    // O pôster que está na janela agora (ou null, se não há pôsteres).
    public PosterSlot CurrentSlot()
    {
        if (slots.Count == 0) return null;
        return slots[CurrentIndex()];
    }

    void Clear()
    {
        slides.Clear();
        slots.Clear();
        if (content == null) return;
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            var c = content.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }
    }

    // O conteúdo ocupa a janela inteira; cada pôster tem a largura da janela e é posicionado por UpdatePositions.
    void Relayout()
    {
        if (content == null || viewport == null) return;
        float w = viewport.rect.width;
        lastSize = viewport.rect.size;

        content.anchorMin = new Vector2(0f, 0f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 0.5f);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;

        for (int i = 0; i < slides.Count; i++)
        {
            var s = slides[i];
            if (s == null) continue;
            s.anchorMin = new Vector2(0f, 0f);
            s.anchorMax = new Vector2(0f, 1f);
            s.pivot = new Vector2(0f, 0.5f);
            s.sizeDelta = new Vector2(w, 0f);
        }

        UpdatePositions();
        UpdateArrows();
    }

    // Cada pôster fica a (posição do pôster - pos) larguras do centro, no caminho mais curto ao redor do círculo.
    void UpdatePositions()
    {
        int n = slides.Count;
        if (n == 0 || viewport == null) return;
        float w = viewport.rect.width;
        for (int i = 0; i < n; i++)
        {
            var s = slides[i];
            if (s == null) continue;
            s.anchoredPosition = new Vector2(Wrap(i - pos, n) * w, 0f);
        }
        UpdatePlayButton();
    }

    // O botão "jogar" fica entre invisível (pôster bloqueado) e visível (pôster desbloqueado), acompanhando o deslize:
    // entre dois pôsteres, a opacidade vai de um valor ao outro conforme a posição. Só em Play.
    void UpdatePlayButton()
    {
        if (!Application.isPlaying || playGroup == null) return;
        int n = slots.Count;
        if (n == 0) { playGroup.alpha = 0f; playGroup.interactable = false; playGroup.blocksRaycasts = false; return; }
        float fl = Mathf.Floor(pos);
        int i0 = ((int)fl % n + n) % n;
        int i1 = (i0 + 1) % n;
        float t = pos - fl;
        float a = Mathf.Lerp(UnlockedValue(i0), UnlockedValue(i1), t);
        playGroup.alpha = a;
        bool on = a > 0.5f;
        playGroup.interactable = on;
        playGroup.blocksRaycasts = on;
    }

    float UnlockedValue(int i)
    {
        return slots[i] != null && !slots[i].IsLocked ? 1f : 0f;
    }

    // Toque no botão "jogar": abre a fase do pôster que está na janela, se ele estiver desbloqueado.
    void PlayCurrent()
    {
        var slot = CurrentSlot();
        if (slot == null || slot.IsLocked || slot.Level == null) return;
        var s = catalog != null ? catalog.settings : null;
        if (s != null && s.sfxPlayPoster != null) Sfx.PlayPersistent(s.sfxPlayPoster, s.soundVolumes.playPoster);
        else Sfx.PlayButton();
        Nav.LoadGame(slot.Level);
    }

    // Leva d para o intervalo [-n/2, n/2).
    static float Wrap(float d, int n)
    {
        return d - n * Mathf.Floor((d + n * 0.5f) / n);
    }

    int CurrentIndex()
    {
        int n = slides.Count;
        if (n == 0) return 0;
        int r = Mathf.RoundToInt(pos) % n;
        return r < 0 ? r + n : r;
    }

    // Os botões "<" e ">" ficam ligados sempre que houver mais de um pôster. Na edição (sem Play) o script não liga nem desliga botões.
    void UpdateArrows()
    {
        if (!Application.isPlaying) return;
        bool on = slides.Count > 1;
        if (previousButton) previousButton.gameObject.SetActive(on);
        if (nextButton) nextButton.gameObject.SetActive(on);
    }

    // ---------- deslizar ----------

    // Vai para o pôster de número "target" (0 = primeiro), pelo caminho mais curto.
    public void GoTo(int target)
    {
        int n = slides.Count;
        if (n < 2 || content == null) return;
        float from = anim != null ? targetPos : Mathf.Round(pos);
        float delta = Wrap(target - from, n);
        SlideTo(from + Mathf.Round(delta));
    }

    // Avança (+1) ou volta (-1) um pôster, em círculo.
    void Step(int dir)
    {
        if (slides.Count < 2 || content == null) return;
        float from = anim != null ? targetPos : Mathf.Round(pos);
        SlideTo(from + dir);
    }

    void SlideTo(float to)
    {
        targetPos = to;
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(Slide(to));
    }

    IEnumerator Slide(float toPos)
    {
        float fromPos = pos;
        float dur = Mathf.Max(0.05f, slideSeconds);
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            k = k * k * (3f - 2f * k);
            pos = Mathf.Lerp(fromPos, toPos, k);
            UpdatePositions();
            yield return null;
        }
        pos = Mathf.Repeat(toPos, Mathf.Max(1, slides.Count));
        targetPos = pos;
        UpdatePositions();
        anim = null;
    }

    float LocalX(PointerEventData e)
    {
        Vector2 p;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, e.position, e.pressEventCamera, out p);
        return p.x;
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (slides.Count < 2 || content == null) return;
        if (anim != null) { StopCoroutine(anim); anim = null; }
        dragging = true;
        dragStartLocalX = LocalX(e);
        dragStartPos = pos;
        lastLocalX = dragStartLocalX;
        lastTime = Time.unscaledTime;
        velocity = 0f;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!dragging) return;
        float x = LocalX(e);
        float now = Time.unscaledTime;
        float dt = Mathf.Max(0.0001f, now - lastTime);
        velocity = Mathf.Lerp(velocity, (x - lastLocalX) / dt, 0.5f);
        lastLocalX = x;
        lastTime = now;

        float w = Mathf.Max(1f, viewport.rect.width);
        pos = dragStartPos - (x - dragStartLocalX) / w;
        UpdatePositions();
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!dragging) return;
        dragging = false;
        float w = Mathf.Max(1f, viewport.rect.width);
        float start = Mathf.Round(dragStartPos);
        float moved = pos - start; // em larguras de pôster; positivo = vai para o seguinte
        float target = start;
        if (Mathf.Abs(velocity) >= flickSpeed) target = start + (velocity < 0f ? 1f : -1f);
        else if (Mathf.Abs(moved) >= swipeFraction) target = start + (moved > 0f ? 1f : -1f);
        SlideTo(target);
    }

    // ---------- pré-visualização na Scene (sem Play) ----------

    // Mostra na Scene os pôsteres das fases, com o progresso salvo. Os objetos são temporários: não entram na cena ao salvar.
    // Os botões "<" e ">" não são alterados.
    public void ApplyPreview()
    {
        if (Application.isPlaying) return;
        if (catalog == null || catalog.levels == null || slidePrefab == null) return;
        viewport = (RectTransform)transform;
        EnsureContent();
        Clear();
        foreach (var l in catalog.levels)
        {
            if (l == null) continue;
            var slot = Instantiate(slidePrefab, content);
            slot.gameObject.name = PreviewPrefix + l.displayName;
            PhasePreview.MarkTemporary(slot.gameObject);
            slot.Setup(l, testState);
            slides.Add((RectTransform)slot.transform);
            slots.Add(slot);
        }
        pos = 0f;
        targetPos = 0f;
        Relayout();
    }

    public void ClearPreview()
    {
        if (Application.isPlaying) return;
        slides.Clear();
        slots.Clear();
        var found = transform.Find(ContentName);
        if (found != null) DestroyImmediate(found.gameObject);
        content = null;
    }
}
