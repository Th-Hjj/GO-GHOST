using UnityEngine;

// Player rounds use these two triggers. Movement, melee and enemy shots use the original solid body.
[DefaultExecutionOrder(100)]
public sealed class ProjectileHitZones : MonoBehaviour
{
    public BoxCollider2D SolidBody { get; private set; }
    public CircleCollider2D Head { get; private set; }
    public BoxCollider2D Torso { get; private set; }
    internal SpriteRenderer HeadSprite => headSprite;

    const float HeadshotRadius = .25f;
    const float Hold = .035f, Fade = .075f;
    SpriteRenderer headSprite, goldOverlay;
    float hitAt = float.NegativeInfinity;
    bool hitSinceLastPose;

    public void Initialize(BoxCollider2D solid, SpriteRenderer posedHead)
    {
        SolidBody = solid;
        headSprite = posedHead;
        Head = gameObject.AddComponent<CircleCollider2D>();
        Head.radius = HeadshotRadius;
        Torso = gameObject.AddComponent<BoxCollider2D>();
        Head.isTrigger = Torso.isTrigger = true;
        SyncToPose();

        // A local overlay also works over the Final Boss rainbow and GHOST's hologram material.
        var overlay = new GameObject("Headshot tint");
        overlay.layer = posedHead.gameObject.layer;
        overlay.transform.SetParent(posedHead.transform, false);
        goldOverlay = overlay.AddComponent<SpriteRenderer>();
        goldOverlay.sprite = posedHead.sprite;
        goldOverlay.sortingLayerID = posedHead.sortingLayerID;
        goldOverlay.sortingOrder = posedHead.sortingOrder + 1;
        goldOverlay.enabled = false;
    }

    public bool IsDamageZone(Collider2D contact) => contact == Head || contact == Torso;

    public void ShowHeadshot()
    {
        hitSinceLastPose = true;
        hitAt = Time.time;
        PaintHead();
    }

    void LateUpdate()
    {
        if (SolidBody.enabled) SyncToPose();
        // Several fixed steps can run before the first rendered frame of an impact.
        if (hitSinceLastPose)
        {
            hitSinceLastPose = false;
            hitAt = Time.time;
        }
        if (goldOverlay.enabled || Time.time - hitAt < Hold + Fade) PaintHead();
    }

    void SyncToPose()
    {
        var bounds = headSprite.sprite.bounds;
        Vector2 center = transform.InverseTransformPoint(headSprite.transform.TransformPoint(bounds.center));
        Vector2 edge = transform.InverseTransformPoint(headSprite.transform.TransformPoint(bounds.center + Vector3.right * bounds.extents.x));
        if (Head.offset != center) Head.offset = center;

        // The torso ends at the visible neck, independent of headshot forgiveness.
        float visibleRadius = Vector2.Distance(center, edge) * StickmanSprites.DiscFill;
        float bottom = SolidBody.offset.y - SolidBody.size.y * .5f;
        float height = Mathf.Clamp(center.y - visibleRadius - bottom, .01f, SolidBody.size.y);
        var offset = new Vector2(SolidBody.offset.x, bottom + height * .5f);
        var size = new Vector2(SolidBody.size.x, height);
        if (Torso.offset != offset) Torso.offset = offset;
        if (Torso.size != size) Torso.size = size;
    }

    void PaintHead()
    {
        float strength = Mathf.Clamp01(1f - (Time.time - hitAt - Hold) / Fade);
        goldOverlay.enabled = strength > 0 && headSprite.enabled && !GameSettings.ReduceFlashing;
        if (goldOverlay.enabled)
        {
            var tint = NeuralPalette.HeadReserved;
            tint.a = strength * headSprite.color.a;
            goldOverlay.color = tint;
        }
    }
}
