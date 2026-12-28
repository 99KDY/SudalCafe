using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>Reusable day emblem with independent localized text.</summary>
public sealed class CNewDayCard : MonoBehaviour
{
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private TMP_Text _heading;
    [SerializeField] private TMP_Text _day;

    public void Show(int day)
    {
        _group.alpha = 0f;
        _heading.text = CLocale.Get("ui.business.new_day_heading", "\uc0c8\ub85c\uc6b4 \ud558\ub8e8");
        _day.text = string.Format(CLocale.Get("ui.business.new_day_number", "{0}\uc77c\ucc28"), day);
    }

    public IEnumerator FadeTo(float target, float duration)
    {
        float from = _group.alpha;
        for (float elapsed = 0f; elapsed < duration;)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            _group.alpha = Mathf.Lerp(from, target, elapsed / duration);
        }
        _group.alpha = target;
    }
}
