using TMPro;
using UI.LazyScrollList;
using UnityEngine;
using UnityEngine.UI;

#nullable disable

namespace NotEnoughRosters;

public class SelectFiltersCell : MonoBehaviour, ILazyScrollListCell
{
    [SerializeField]
    public Button selectFiltersButton;

    [SerializeField]
    public TMP_Text buttonText;

    public int ListIndex { get; private set; }

    public RectTransform RectTransform => (RectTransform)transform;

    public void Configure(int listIndex, object data)
    {
        ListIndex = listIndex;
        if (selectFiltersButton != null)
        {
            selectFiltersButton.onClick.RemoveAllListeners();
            selectFiltersButton.onClick.AddListener(() =>
            {
                NotEnoughRostersSettingsWindow.Shared?.Show();
            });
        }
    }

    public static SelectFiltersCell Create(Transform parent, GameObject template = null)
    {
        var go = new GameObject("SelectFiltersCell", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(0f, 30f);

        var cell = go.AddComponent<SelectFiltersCell>();

        TMP_Text templateText = null;
        if (template != null)
        {
            templateText = template.GetComponentInChildren<TMP_Text>(true);
        }

        var buttonGo = new GameObject("SelectFiltersButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonGo.transform.SetParent(go.transform, false);
        var buttonRt = (RectTransform)buttonGo.transform;
        buttonRt.anchorMin = new Vector2(0f, 0f);
        buttonRt.anchorMax = new Vector2(1f, 1f);
        buttonRt.offsetMin = new Vector2(8f, 2f);
        buttonRt.offsetMax = new Vector2(-8f, -2f);

        var img = buttonGo.GetComponent<Image>();
        img.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);

        var btn = buttonGo.GetComponent<Button>();
        cell.selectFiltersButton = btn;

        var btnTextGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        btnTextGo.transform.SetParent(buttonGo.transform, false);
        var btnTextRt = (RectTransform)btnTextGo.transform;
        btnTextRt.anchorMin = new Vector2(0f, 0f);
        btnTextRt.anchorMax = new Vector2(1f, 1f);
        btnTextRt.offsetMin = Vector2.zero;
        btnTextRt.offsetMax = Vector2.zero;

        var btnTmp = btnTextGo.GetComponent<TextMeshProUGUI>();
        btnTmp.alignment = TextAlignmentOptions.Center;
        btnTmp.fontSize = 13f;
        btnTmp.text = "Select filters";
        if (templateText != null)
        {
            btnTmp.font = templateText.font;
            btnTmp.color = templateText.color;
        }
        cell.buttonText = btnTmp;

        return cell;
    }
}
