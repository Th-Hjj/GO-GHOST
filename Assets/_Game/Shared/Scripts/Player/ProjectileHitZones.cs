using UnityEngine;

// Player rounds use these two triggers. Movement, melee and enemy shots use the original solid body.
[DefaultExecutionOrder(100)]
public sealed class ProjectileHitZones : MonoBehaviour
{
    public BoxCollider2D SolidBody { get; private set; }
    public CircleCollider2D Head { get; private set; }
    public BoxCollider2D Torso { get; private set; }
    internal SpriteRenderer HeadSprite { get; private set; }

    const float HeadshotRadius = .25f;

    public void Initialize(BoxCollider2D solid, SpriteRenderer posedHead)
    {
        SolidBody = solid;
        HeadSprite = posedHead;
        Head = gameObject.AddComponent<CircleCollider2D>();
        Head.radius = HeadshotRadius;
        Torso = gameObject.AddComponent<BoxCollider2D>();
        Head.isTrigger = Torso.isTrigger = true;
        SyncToPose();
    }

    public bool IsDamageZone(Collider2D contact) => contact == Head || contact == Torso;

    void LateUpdate()
    {
        if (SolidBody.enabled) SyncToPose();
    }

    void SyncToPose()
    {
        var bounds = HeadSprite.sprite.bounds;
        Vector2 center = transform.InverseTransformPoint(HeadSprite.transform.TransformPoint(bounds.center));
        Vector2 edge = transform.InverseTransformPoint(HeadSprite.transform.TransformPoint(bounds.center + Vector3.right * bounds.extents.x));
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
}
