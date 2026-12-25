using System;
using System.Collections.Generic;
using UnityEngine;

public class CreditPickup : PickupBase
{
    public static event Action<int> OnCreditCollected;
    private static readonly List<CreditPickup> activeCredits = new List<CreditPickup>(256);

    [Header("Credit")]
    [SerializeField] private int creditValue = 1;

    public static void MagnetAll()
    {
        for (int i = 0; i < activeCredits.Count; i++)
        {
            if (activeCredits[i] != null && activeCredits[i].gameObject.activeSelf)
                activeCredits[i].ForceMagnet();
        }
    }

    public void Setup(int value, Vector2 popVelocity)
    {
        creditValue = value;
        Launch(popVelocity);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        activeCredits.Add(this);
    }

    private void OnDisable()
    {
        activeCredits.Remove(this);
    }

    protected override void OnCollected(PlayerController player)
    {
        OnCreditCollected?.Invoke(creditValue);
    }
}