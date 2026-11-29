using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Quản lý bóng mờ (Afterimage) 2 lớp (Body + Head) khi nhân vật lướt (Dash).
/// Tự động tái sử dụng qua Object Pool để không gây rác bộ nhớ (GC).
/// </summary>
public class AfterimageGhost : MonoBehaviour
{
    private static readonly Queue<AfterimageGhost> Pool = new Queue<AfterimageGhost>();

    private SortingGroup _sortingGroup;
    private SpriteRenderer _bodySr;
    private SpriteRenderer _headSr;

    private Color _baseColor;
    private float _duration;
    private float _elapsed;

    /// <summary>
    /// Sinh một bóng mờ tại vị trí hiện tại của Body &amp; Head.
    /// </summary>
    public static void Spawn(
        SpriteRenderer sourceBody,
        SpriteRenderer sourceHead,
        Vector3 rootPosition,
        Color tintColor,
        float fadeDuration,
        string sortingLayerName = "Entities",
        int sortingOrder = -1)
    {
        if (sourceBody == null && sourceHead == null) return;

        AfterimageGhost ghost = GetFromPool();
        ghost.Activate(sourceBody, sourceHead, rootPosition, tintColor, fadeDuration, sortingLayerName, sortingOrder);
    }

    private static AfterimageGhost GetFromPool()
    {
        while (Pool.Count > 0)
        {
            AfterimageGhost item = Pool.Dequeue();
            if (item != null)
            {
                return item;
            }
        }

        GameObject go = new GameObject("AfterimageGhost");
        AfterimageGhost created = go.AddComponent<AfterimageGhost>();
        created.BuildHierarchy();
        return created;
    }

    private void BuildHierarchy()
    {
        _sortingGroup = gameObject.AddComponent<SortingGroup>();

        GameObject bodyGo = new GameObject("GhostBody");
        bodyGo.transform.SetParent(transform, false);
        _bodySr = bodyGo.AddComponent<SpriteRenderer>();
        _bodySr.sortingOrder = 0;

        GameObject headGo = new GameObject("GhostHead");
        headGo.transform.SetParent(transform, false);
        _headSr = headGo.AddComponent<SpriteRenderer>();
        _headSr.sortingOrder = 1;
    }

    private void Activate(
        SpriteRenderer sourceBody,
        SpriteRenderer sourceHead,
        Vector3 rootPosition,
        Color tintColor,
        float fadeDuration,
        string sortingLayerName,
        int sortingOrder)
    {
        transform.position = rootPosition;
        _sortingGroup.sortingLayerName = sortingLayerName;
        _sortingGroup.sortingOrder = sortingOrder;

        CopyRendererState(sourceBody, _bodySr, sortingLayerName, 0);
        CopyRendererState(sourceHead, _headSr, sortingLayerName, 1);

        _baseColor = tintColor;
        _duration = Mathf.Max(0.05f, fadeDuration);
        _elapsed = 0f;

        ApplyAlpha(_baseColor.a);
        gameObject.SetActive(true);
    }

    private static void CopyRendererState(SpriteRenderer src, SpriteRenderer dst, string sortingLayer, int order)
    {
        if (src == null || src.sprite == null || !src.enabled)
        {
            dst.enabled = false;
            return;
        }

        dst.enabled = true;
        dst.sprite = src.sprite;
        dst.flipX = src.flipX;
        dst.flipY = src.flipY;
        dst.sortingLayerName = sortingLayer;
        dst.sortingOrder = order;
        dst.transform.position = src.transform.position;
        dst.transform.rotation = src.transform.rotation;
        dst.transform.localScale = src.transform.lossyScale;
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);
        float currentAlpha = Mathf.Lerp(_baseColor.a, 0f, t);
        ApplyAlpha(currentAlpha);

        if (t >= 1f)
        {
            gameObject.SetActive(false);
            Pool.Enqueue(this);
        }
    }

    private void ApplyAlpha(float alpha)
    {
        Color c = new Color(_baseColor.r, _baseColor.g, _baseColor.b, alpha);
        if (_bodySr != null && _bodySr.enabled) _bodySr.color = c;
        if (_headSr != null && _headSr.enabled) _headSr.color = c;
    }
}
