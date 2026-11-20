using UnityEngine;

// Ledge sense shared by every grounded enemy. The rule: a drop of up to maxDropHeights times the
// enemy's own height is fine to step off; a deeper one only while actively chasing the player
// (moving toward them). Retreating, dashing away and patrolling never take a big drop.
public static class GroundSense
{
    // Distance from the feet down to the ground just past the front edge (+infinity if nothing below).
    // rise = how far above the feet the check starts (walkers on slopes pass more, so rising ground ahead isn't missed)
    public static float DropAhead(Bounds body, int dir, float lookAhead, int groundMask, float maxDepth = 40f, float rise = 0.1f)
    {
        var origin = new Vector2(body.center.x + dir * (body.extents.x + lookAhead), body.min.y + rise);
        var hit = Physics2D.Raycast(origin, Vector2.down, maxDepth, groundMask);
        return hit ? Mathf.Max(0f, hit.distance - rise) : float.PositiveInfinity;
    }

    // A slope ahead isn't a wall, only ground too steep to walk
    public static bool WallAhead(Bounds body, int dir, int groundMask)
    {
        var hit = Physics2D.Raycast(body.center, Vector2.right * dir, body.extents.x + 0.3f, groundMask);
        return hit && hit.normal.y < 0.5f;
    }

    public static bool CanStep(Bounds body, int dir, float lookAhead, int groundMask, float maxDropHeights, bool chasing, float rise = 0.1f)
    {
        if (WallAhead(body, dir, groundMask)) return false;
        float drop = DropAhead(body, dir, lookAhead, groundMask, 40f, rise);
        if (drop <= body.size.y * maxDropHeights) return true;
        return chasing && !float.IsPositiveInfinity(drop);
    }
}
