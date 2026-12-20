using System.Collections.Generic;
using UnityEngine;

/// <summary>Marks a background house or lamp post so PlayerDepthLighting knows what is behind / above the player.</summary>
[RequireComponent(typeof(SpriteRenderer))]
public class DepthLightSource : MonoBehaviour
{
    public enum Kind { House, Lamp }

    public Kind kind;
    [Tooltip("Lamp only: lantern position relative to this object (world units).")]
    public Vector2 lightOffset;

    public static readonly List<DepthLightSource> All = new List<DepthLightSource>();

    SpriteRenderer _sr;

    void OnEnable()
    {
        _sr = GetComponent<SpriteRenderer>();
        All.Add(this);
    }

    void OnDisable() { All.Remove(this); }

    public Bounds Bounds { get { return _sr != null ? _sr.bounds : new Bounds(transform.position, Vector3.one); } }
    public Vector2 LightPos { get { return (Vector2)transform.position + lightOffset; } }
}
