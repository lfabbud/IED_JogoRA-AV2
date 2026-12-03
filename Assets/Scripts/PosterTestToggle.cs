using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Opção de teste em tela do menu de jogos: o checkbox "Pôster bloqueado (teste)", no canto superior esquerdo.
// Criado inteiramente por script (nada a montar na cena ou no prefab), no mesmo padrão do checkbox "Show boxes" do jogo.
// Marcado = o pôster que está na janela do carrossel aparece bloqueado; desmarcado = desbloqueado. Só visual: não altera o progresso salvo.
// O MenuController cria este script, mostra e esconde o checkbox e informa o estado do pôster atual.
public class PosterTestToggle : MonoBehaviour
{
    // Disparado ao tocar no checkbox.
    public event System.Action Toggled;

    GameObject root;
    Image mark;

    void Awake()
    {
        root = new GameObject("PosterTestToggle");
        root.transform.SetParent(transform, false);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();

        var row = new GameObject("Linha", typeof(RectTransform), typeof(Image), typeof(Button));
        row.transform.SetParent(root.transform, false);
        var rect = (RectTransform)row.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(20f, -20f);
        rect.sizeDelta = new Vector2(620f, 90f);
        var bg = row.GetComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.6f);
        var btn = row.GetComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(Sfx.PlayButton);
        btn.onClick.AddListener(() => { if (Toggled != null) Toggled(); });

        var box = new GameObject("Caixa", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(row.transform, false);
        var br = (RectTransform)box.transform;
        br.anchorMin = new Vector2(0f, 0.5f);
        br.anchorMax = new Vector2(0f, 0.5f);
        br.pivot = new Vector2(0f, 0.5f);
        br.anchoredPosition = new Vector2(20f, 0f);
        br.sizeDelta = new Vector2(52f, 52f);
        box.GetComponent<Image>().color = Color.white;
        box.GetComponent<Image>().raycastTarget = false;

        var m = new GameObject("Marca", typeof(RectTransform), typeof(Image));
        m.transform.SetParent(box.transform, false);
        var mr = (RectTransform)m.transform;
        mr.anchorMin = Vector2.zero;
        mr.anchorMax = Vector2.one;
        mr.offsetMin = new Vector2(9f, 9f);
        mr.offsetMax = new Vector2(-9f, -9f);
        mark = m.GetComponent<Image>();
        mark.color = new Color(0.1f, 0.6f, 0.2f, 1f);
        mark.enabled = false;
        mark.raycastTarget = false;

        var tgo = new GameObject("Texto", typeof(RectTransform));
        tgo.transform.SetParent(row.transform, false);
        var t = tgo.AddComponent<TextMeshProUGUI>();
        if (LevelThemeApplier.ButtonFont != null) t.font = LevelThemeApplier.ButtonFont;
        t.text = "Pôster bloqueado (teste)";
        t.fontSize = 34f;
        t.alignment = TextAlignmentOptions.Left;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.color = Color.white;
        t.raycastTarget = false;
        var tr = (RectTransform)tgo.transform;
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(96f, 0f);
        tr.offsetMax = new Vector2(-12f, 0f);

        root.SetActive(false);
    }

    // Marcado = o pôster atual está bloqueado.
    public void SetMark(bool locked)
    {
        if (mark != null && mark.enabled != locked) mark.enabled = locked;
    }

    public void SetVisible(bool visible)
    {
        if (root != null && root.activeSelf != visible) root.SetActive(visible);
    }
}
