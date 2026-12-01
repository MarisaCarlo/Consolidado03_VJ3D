using UnityEngine;

/// <summary>Icono sobre la evidencia: orientacion hacia la camara y movimiento suave.</summary>
public sealed class AgentPEvidenceBillboard : MonoBehaviour
{
    public float bobAmplitude = 0.08f;
    public float bobSpeed = 1.6f;
    private Vector3 localBase;
    private Camera cachedCamera;

    private void Awake()
    {
        localBase = transform.localPosition;
        cachedCamera = Camera.main;
    }

    private void LateUpdate()
    {
        if (!cachedCamera) cachedCamera = Camera.main;
        transform.localPosition = localBase + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
        if (cachedCamera) transform.rotation = cachedCamera.transform.rotation;
    }
}
