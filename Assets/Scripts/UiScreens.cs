using System.Collections.Generic;
using UnityEngine;

// Mostra uma tela e esconde as outras da lista, com fade (durações em Game Settings > Fades).
// A tela que sai some por inteiro e só depois a nova entra. Duas telas com o mesmo fundo mantêm o fundo parado e só o conteúdo faz fade.
// A primeira tela mostrada em cada cena entra com Scene Fade In Seconds; as outras da lista somem na hora.
public class UiScreens : MonoBehaviour
{
    public GameObject[] screens;

    bool shownOnce;

    public void Show(GameObject target)
    {
        if (screens == null) return;

        if (!Application.isPlaying)
        {
            foreach (var s in screens)
            {
                if (s != null) s.SetActive(s == target);
            }
            return;
        }

        bool first = !shownOnce;
        shownOnce = true;

        var outgoing = new List<GameObject>();
        foreach (var s in screens)
        {
            if (s == null || s == target) continue;
            if (first) ScreenFade.SetActiveNow(s, false);
            else if (s.activeSelf) outgoing.Add(s);
        }

        if (first)
        {
            if (target != null)
            {
                ScreenFade.SetActiveNow(target, false);
                ScreenFade.ShowFirstScreen(target);
            }
            return;
        }

        ScreenFade.Transition(outgoing, target);
    }
}
