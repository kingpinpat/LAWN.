using System;
using UnityEngine;

/// <summary>One item in the shop: what it is called, what it costs and the prefab it places.</summary>
[Serializable]
public class ShopEntry
{
    public string displayName = "Ornament";
    public int price = 1000;
    public GameObject prefab;
}
