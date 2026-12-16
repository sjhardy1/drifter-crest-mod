using System.Collections;
using UnityEngine;

namespace DrifterCrest;

/// <summary>
/// The crest's passive: Hornet moves faster sideways while she's in the air, however she's
/// moving: running, dashing, dash jumping or floating with Drifter's Cloak.
/// </summary>
/// <remarks>
/// Those are each moved by different code, some of it in FSMs, so instead of changing each, this
/// speeds her up only for the physics step itself. Just before the step it multiplies her
/// sideways speed, and just after it divides it back, so the game always sees and sets her
/// normal speeds and nothing builds up. Dividing also keeps a stop against a wall a stop.
/// Runs after every other script's FixedUpdate, so it sees the speed they set.
/// It also makes a Sharpdart cast for free by the Drifter's blessing go farther, the same way.
/// </remarks>
[DefaultExecutionOrder(10000)]
internal sealed class AirSpeed : MonoBehaviour
{
    private static readonly WaitForFixedUpdate AfterPhysics = new();

    private HeroController _hc = null!;
    private float _factor = 1f;
    private bool _boosted;

    private void Awake() => _hc = GetComponent<HeroController>();

    private void OnEnable() => StartCoroutine(Restore());

    private void OnDisable() => Unboost();

    private void FixedUpdate()
    {
        Unboost();
        if (!DrifterCrestPlugin.Crest.IsEquipped || !_hc.rb2d)
            return;
        float factor = Applies() ? Settings.AirSpeed.Value : 1f;
        if (BlessedSkills.Charging)
            factor *= Settings.BlessingHitbox.Value;
        if (factor <= 1f)
            return;
        _factor = factor;
        Vector2 v = _hc.rb2d.linearVelocity;
        _hc.rb2d.linearVelocity = new Vector2(v.x * _factor, v.y);
        _boosted = true;
    }

    private IEnumerator Restore()
    {
        while (true)
        {
            yield return AfterPhysics;
            Unboost();
        }
    }

    private void Unboost()
    {
        if (!_boosted)
            return;
        _boosted = false;
        if (!_hc || !_hc.rb2d)
            return;
        Vector2 v = _hc.rb2d.linearVelocity;
        _hc.rb2d.linearVelocity = new Vector2(v.x / _factor, v.y);
    }

    private bool Applies()
    {
        HeroControllerStates s = _hc.cState;
        // Knockback, scene transitions and dying keep their own speeds.
        return !s.onGround && !s.wallSliding && !s.recoiling && !s.transitioning
            && !s.dead && !s.hazardDeath && !s.hazardRespawning;
    }
}
