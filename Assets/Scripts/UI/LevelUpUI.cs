using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class LevelUpUI : MonoBehaviour
{
    [System.Serializable]
    public struct CardUI
    {
        public GameObject root;
        public Button button;
        public Image icon;
        public TMP_Text titleText;
        public TMP_Text levelText;
        public TMP_Text descText;
    }

    [Header("Level-Up Panel")]
    [SerializeField] private GameObject panel;
    [SerializeField] private CardUI[] cards = new CardUI[3];

    [Header("Optional EXP Bar")]
    [SerializeField] private Slider expSlider;
    [SerializeField] private TMP_Text levelText;

    private List<UpgradeData> currentChoices;

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);

        for (int i = 0; i < cards.Length; i++)
        {
            int index = i;
            if (cards[i].button != null)
                cards[i].button.onClick.AddListener(() => OnCardClicked(index));
        }
    }

    private void OnEnable()
    {
        UpgradeManager.OnUpgradeChoicesReady += ShowChoices;
        UpgradeManager.OnUpgradeMenuClosed += HidePanel;
        ExperienceManager.OnExpUpdated += UpdateExpBar;
    }

    private void OnDisable()
    {
        UpgradeManager.OnUpgradeChoicesReady -= ShowChoices;
        UpgradeManager.OnUpgradeMenuClosed -= HidePanel;
        ExperienceManager.OnExpUpdated -= UpdateExpBar;
    }

    private void ShowChoices(List<UpgradeData> choices)
    {
        currentChoices = choices;
        if (panel != null) panel.SetActive(true);

        for (int i = 0; i < cards.Length; i++)
        {
            if (i < choices.Count)
            {
                UpgradeData data = choices[i];
                int nextLvl = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetLevel(data.id) + 1 : 1;

                cards[i].root.SetActive(true);
                if (cards[i].icon != null)
                {
                    cards[i].icon.sprite = data.icon;
                    cards[i].icon.enabled = data.icon != null;
                }
                if (cards[i].titleText != null) cards[i].titleText.text = data.displayName;
                if (cards[i].levelText != null) cards[i].levelText.text = nextLvl == 1 ? "NEW" : $"LVL {nextLvl}";
                if (cards[i].descText != null) cards[i].descText.text = data.description;
            }
            else
            {
                cards[i].root.SetActive(false);
            }
        }
    }

    private void HidePanel()
    {
        if (panel != null) panel.SetActive(false);
    }

    private void OnCardClicked(int index)
    {
        if (currentChoices == null || index >= currentChoices.Count) return;
        UpgradeManager.Instance.SelectUpgrade(currentChoices[index]);
    }

    private void UpdateExpBar(int current, int needed, int level)
    {
        if (expSlider != null)
            expSlider.value = needed > 0 ? (float)current / needed : 0f;

        if (levelText != null)
            levelText.text = $"LVL {level}";
    }
}