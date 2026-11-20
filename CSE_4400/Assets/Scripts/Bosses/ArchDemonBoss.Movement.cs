using System.Collections;
using UnityEngine;

// Arch Demon, movement (hover, fly, teleport) and small helpers (see ArchDemonBoss.cs)
public partial class ArchDemonBoss
{
    // ---------- Movement ----------

    // Wait in place, bobbing, optionally turning to face the player
    private IEnumerator Hold(float seconds, bool face = true)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (face) FacePlayer();
            HoverStep();
            yield return null;
        }
    }

    // Glide along a curve that arcs up over the arena
    private IEnumerator FlyTo(Vector2 target, float duration, float arc)
    {
        Vector2 start = anchor;
        var control = new Vector2((start.x + target.x) * 0.5f, Mathf.Min(Mathf.Max(start.y, target.y) + arc, floorY + ceiling));
        Play("Idle");
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float e = Mathf.SmoothStep(0f, 1f, t / duration);
            anchor = (1f - e) * (1f - e) * start + 2f * (1f - e) * e * control + e * e * target;
            FacePlayer();
            HoverStep();
            yield return null;
        }
        anchor = target;
    }

    private IEnumerator TeleportTo(Vector2 target)
    {
        yield return TeleportOut();
        yield return new WaitForSeconds(0.15f);
        anchor = target;
        transform.position = anchor;
        FacePlayer();
        yield return TeleportIn();
    }

    // White flash, squash into a thin line, vanish (duration < 0 = teleportTime)
    private IEnumerator TeleportOut(float duration = -1f)
    {
        if (duration < 0f) duration = teleportTime;
        Play("Flash");
        Sparks();
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float e = t / duration;
            squashX = 1f - e;
            squashY = 1f + 0.5f * e;
            HoverStep();
            yield return null;
        }
        squashX = squashY = 1f;
        SetVisible(false);
    }

    // The reverse: a thin white line grows back into the boss, then the sparkles settle (the Hurt clip's last frames)
    private IEnumerator TeleportIn(float duration = -1f)
    {
        if (duration < 0f) duration = teleportTime;
        SetVisible(true);
        Play("Flash");
        Sparks();
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float e = t / duration;
            squashX = e;
            squashY = 1.5f - 0.5f * e;
            HoverStep();
            yield return null;
        }
        squashX = squashY = 1f;
        PlayOnce("Appear", 0.25f);
    }

    private void HoverStep()
    {
        bobTime += Time.deltaTime;
        transform.position = anchor + Vector2.up * (Mathf.Sin(bobTime * bobSpeed) * bobHeight);
    }

    private void Sparks()
    {
        if (teleportSparks != null) Instantiate(teleportSparks, transform.position, Quaternion.identity).Play();
    }

    // ---------- Helpers ----------

    private void Play(string clip)
    {
        if (anim != null) anim.Play(clip, 0, 0f);
        idleTimer = 0f;
    }

    // Play a one-shot clip, then return to Idle after its length
    private void PlayOnce(string clip, float length)
    {
        Play(clip);
        idleTimer = length;
    }

    private void FacePlayer()
    {
        if (player == null) return;
        float dx = PlayerPoint().x - transform.position.x;
        if (Mathf.Abs(dx) > 0.05f) facing = dx > 0f ? 1 : -1;
    }

    private Vector2 PlayerPoint()
    {
        if (playerCollider != null) return playerCollider.bounds.center;
        return player != null ? (Vector2)player.position : anchor;
    }

    private float DistanceToPlayer() => Vector2.Distance(PlayerPoint(), transform.position);

    private int SideAwayFromPlayer() => PlayerPoint().x > centerX ? -1 : 1;

    private Vector2 Perch(int side) => new Vector2(centerX + side * perchX, floorY + perchHeight);

    private bool NearAPerch() =>
        Vector2.Distance(anchor, Perch(-1)) < 2f || Vector2.Distance(anchor, Perch(1)) < 2f;

    private Vector2 CastWorldPoint() => (Vector2)transform.position + new Vector2(castPoint.x * facing, castPoint.y);

    // Behind the player (the way they aren't facing); in front instead if a wall is in the way
    private Vector2 BehindPlayer()
    {
        Vector2 p = PlayerPoint();
        int playerFacing = player != null && player.localScale.x < 0f ? -1 : 1;
        float x = p.x - playerFacing * behindDistance;
        if (Mathf.Abs(x - centerX) > halfWidth) x = p.x + playerFacing * behindDistance;
        return ClampToArena(new Vector2(x, p.y + 0.15f));
    }

    private Vector2 ClampToArena(Vector2 p) => new Vector2(
        Mathf.Clamp(p.x, centerX - halfWidth, centerX + halfWidth),
        Mathf.Clamp(p.y, floorY + minHeight, floorY + ceiling));

    // Arena box, perches and flight height in the Scene view when selected
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireCube(new Vector3(centerX, floorY + (minHeight + ceiling) * 0.5f),
            new Vector3(halfWidth * 2f, ceiling - minHeight));
        Gizmos.DrawWireSphere(Perch(-1), 0.3f);
        Gizmos.DrawWireSphere(Perch(1), 0.3f);
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(new Vector3(centerX - airSweep, floorY + airHeight), new Vector3(centerX + airSweep, floorY + airHeight));
    }
}
