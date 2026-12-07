using HarmonyLib;
using TMPro;
using UI.EngineRoster;
using UI.LazyScrollList;
using UnityEngine;
using UnityEngine.UI;

#nullable disable

namespace NotEnoughRosters;

public class FilterLabelCell : MonoBehaviour, ILazyScrollListCell
{
    [SerializeField]
    public TMP_Text label;

    [SerializeField]
    public Button hideButton;

    [SerializeField]
    public TMP_Text hideButtonText;

    public int ListIndex { get; private set; }

    public RectTransform RectTransform => (RectTransform)transform;

    public void Configure(int listIndex, object data)
    {
        ListIndex = listIndex;
        if (data is FilterLabelRowData filterData)
        {
            if (label != null)
                label.text = $"<style=H2><b>{filterData.Title}</b></style>";

            if (hideButton != null)
            {
                if (filterData.CanHide)
                {
                    hideButton.gameObject.SetActive(true);
                    if (hideButtonText != null)
                        hideButtonText.text = filterData.IsHidden ? "Show" : "Hide";

                    hideButton.onClick.RemoveAllListeners();
                    hideButton.onClick.AddListener(() =>
                    {
                        filterData.ToggleHide();
                        if (EngineRosterPanel.Shared != null)
                        {
                            Traverse.Create(EngineRosterPanel.Shared).Method("Rebuild").GetValue();
                        }
                    });
                }
                else
                {
                    hideButton.gameObject.SetActive(false);
                }
            }
        }
        else if (data is string str)
        {
            if (label != null)
                label.text = $"<style=H2><b>{str}</b></style>";

            if (hideButton != null)
                hideButton.gameObject.SetActive(false);
        }
    }

    public static FilterLabelCell Create(Transform parent, GameObject template = null)
    {
        var go = new GameObject("FilterLabelCell", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(0f, 30f);

        var cell = go.AddComponent<FilterLabelCell>();

        TMP_Text templateText = null;
        if (template != null)
        {
            templateText = template.GetComponentInChildren<TMP_Text>(true);
        }

        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(go.transform, false);
        var labelRt = (RectTransform)labelGo.transform;
        labelRt.anchorMin = new Vector2(0f, 0f);
        labelRt.anchorMax = new Vector2(1f, 1f);
        labelRt.offsetMin = new Vector2(8f, 0f);
        labelRt.offsetMax = new Vector2(-70f, 0f);

        var labelTmp = labelGo.GetComponent<TextMeshProUGUI>();
        labelTmp.alignment = TextAlignmentOptions.MidlineLeft;
        labelTmp.raycastTarget = false;
        if (templateText != null)
        {
            labelTmp.font = templateText.font;
            labelTmp.fontSize = templateText.fontSize;
            labelTmp.color = templateText.color;
        }
        cell.label = labelTmp;

        var buttonGo = new GameObject("HideButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonGo.transform.SetParent(go.transform, false);
        var buttonRt = (RectTransform)buttonGo.transform;
        buttonRt.anchorMin = new Vector2(1f, 0.5f);
        buttonRt.anchorMax = new Vector2(1f, 0.5f);
        buttonRt.pivot = new Vector2(1f, 0.5f);
        buttonRt.sizeDelta = new Vector2(55f, 22f);
        buttonRt.anchoredPosition = new Vector2(-8f, 0f);

        var img = buttonGo.GetComponent<Image>();
        img.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);

        var btn = buttonGo.GetComponent<Button>();
        cell.hideButton = btn;

        var btnTextGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        btnTextGo.transform.SetParent(buttonGo.transform, false);
        var btnTextRt = (RectTransform)btnTextGo.transform;
        btnTextRt.anchorMin = new Vector2(0f, 0f);
        btnTextRt.anchorMax = new Vector2(1f, 1f);
        btnTextRt.offsetMin = Vector2.zero;
        btnTextRt.offsetMax = Vector2.zero;

        var btnTmp = btnTextGo.GetComponent<TextMeshProUGUI>();
        btnTmp.alignment = TextAlignmentOptions.Center;
        btnTmp.fontSize = 12f;
        btnTmp.text = "Hide";
        if (templateText != null)
        {
            btnTmp.font = templateText.font;
            btnTmp.color = templateText.color;
        }
        cell.hideButtonText = btnTmp;

        return cell;
    }
}
