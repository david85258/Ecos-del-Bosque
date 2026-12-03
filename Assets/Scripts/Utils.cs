using System;
using UnityEngine;

public class Utils : MonoBehaviour
{
    public static Utils Instance;

    [SerializeField] public GameObject avisoInteractuar;

    private void Awake()
    {
        Instance = this;
    }
}
