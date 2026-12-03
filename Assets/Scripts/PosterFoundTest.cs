using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Opção de teste em tela do scanner (SCN_2.Scanner): uma caixa para cada fase, no canto superior esquerdo, para simular que o pôster foi encontrado.
// Criada inteiramente por script (nada a montar na cena ou em prefab), no mesmo padrão do checkbox "Show boxes" do jogo.
// A caixa fica marcada quando a fase já está desbloqueada. Tocar na caixa dispara "Found" com a fase, e o PosterScanner reage como ao reconhecer o pôster de verdade.
// Só aparece quando Show Poster Simulator (Poster Scanner) está ligado. Desligue antes do build final.
public class PosterFoundTest : MonoBehaviour
{
    // Disparado ao tocar na caixa de uma fase.
    public event System.Action<LevelConfig> Found;

    GameObject root;
    readonly System.Collections.Generic.List<LevelConfig> levels = new System.Collections.Generic.List<LevelConfig>();
    readonly System.Collections.Generic.List<Image> marks = new System.Collections.Generic.List<Image>();

    // Cria o canvas e uma caixa para cada fase da lista.
    public void Build(LevelConfig[] all)
    {
        if (root != null || all == null) return;

        root = new GameObject("PosterFoundTest");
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

        int row = 0;
        foreach (var level in all)
        {
            if (level == null) continue;
            AddRow(level, row);
            row++;
        }
        root.SetActive(false);
    }

    void AddRow(LevelConfig level, int index)
    {
        var go = new GameObject("Linha_" + level.displayName, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(root.transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(20f, -20f - index * 100f);
        rect.sizeDelta = new Vector2(620f, 90f);
        var bg = go.GetComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.6f);
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = bg;
        var l = level;
        btn.onClick.AddListener(() => { if (Found != null) Found(l); });

        var box = new GameObject("Caixa", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(go.transform, false);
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
        var mark = m.GetComponent<Image>();
        mark.color = new Color(0.1f, 0.6f, 0.2f, 1f);
        mark.enabled = false;
        mark.raycastTarget = false;

        var tgo = new GameObject("Texto", typeof(RectTransform));
        tgo.transform.SetParent(go.transform, false);
        var t = tgo.AddComponent<TextMeshProUGUI>();
        if (LevelThemeApplier.ButtonFont != null) t.font = LevelThemeApplier.ButtonFont;
        t.text = "Pôster encontrado: " + level.displayName;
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

        levels.Add(level);
        marks.Add(mark);
    }

    // Cada caixa fica marcada enquanto a fase estiver desbloqueada.
    void Update()
    {
        if (root == null || !root.activeSelf) return;
        for (int i = 0; i < levels.Count; i++)
        {
            bool unlocked = SaveSystem.IsUnlocked(levels[i]);
            if (marks[i] != null && marks[i].enabled != unlocked) marks[i].enabled = unlocked;
        }
    }

    public void SetVisible(bool visible)
    {
        if (root != null && root.activeSelf != visible) root.SetActive(visible);
    }
}
