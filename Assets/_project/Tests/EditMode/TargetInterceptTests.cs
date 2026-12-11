using NUnit.Framework;
using UnityEngine;

public class TargetInterceptTests
{
    [Test]
    public void TryCalculateInterceptPosition_StationaryTarget_ReturnsTargetPosition()
    {
        Vector3 shooterPos = Vector3.zero;
        Vector3 targetPos = new Vector3(0f, 0f, 400f);

        bool found = TargetIndicator.TryCalculateInterceptPosition(
            shooterPos, Vector3.zero, targetPos, Vector3.zero, 200f, out Vector3 intercept);

        Assert.That(found, Is.True);
        Assert.That(Vector3.Distance(intercept, targetPos), Is.LessThan(0.01f));
    }

    [Test]
    public void TryCalculateInterceptPosition_PerpendicularTarget_MatchesBallisticTimeOfFlight()
    {
        Vector3 shooterPos = new Vector3(10f, -5f, 0f);
        Vector3 shooterVel = new Vector3(0f, 0f, 50f);
        Vector3 targetPos = new Vector3(0f, 20f, 500f);
        Vector3 targetVel = new Vector3(80f, 10f, 0f);
        float projectileSpeed = 250f;

        bool found = TargetIndicator.TryCalculateInterceptPosition(
            shooterPos, shooterVel, targetPos, targetVel, projectileSpeed, out Vector3 intercept);

        Assert.That(found, Is.True);

        // Verify projectile time-of-flight equals relative target travel time to the intercept point.
        Vector3 relVel = targetVel - shooterVel;
        float projectileFlightTime = Vector3.Distance(shooterPos, intercept) / projectileSpeed;
        Vector3 expectedTargetPosInShooterFrame = targetPos + (relVel * projectileFlightTime);

        Assert.That(Vector3.Distance(intercept, expectedTargetPosInShooterFrame), Is.LessThan(0.1f));
    }

    [Test]
    public void TryCalculateInterceptPosition_TargetRecedingFasterThanProjectile_ReturnsFalse()
    {
        Vector3 shooterPos = Vector3.zero;
        Vector3 targetPos = new Vector3(0f, 0f, 300f);
        Vector3 targetVel = new Vector3(0f, 0f, 400f);

        bool found = TargetIndicator.TryCalculateInterceptPosition(
            shooterPos, Vector3.zero, targetPos, targetVel, 200f, out _);

        Assert.That(found, Is.False);
    }

    [Test]
    public void TryCalculateInterceptPosition_ZeroProjectileSpeed_ReturnsFalse()
    {
        bool found = TargetIndicator.TryCalculateInterceptPosition(
            Vector3.zero, Vector3.zero, new Vector3(0f, 0f, 100f), Vector3.zero, 0f, out _);

        Assert.That(found, Is.False);
    }

    [Test]
    public void TryCalculateInterceptPosition_ExactSpeedClosingBranch_SolvesLinearIntercept()
    {
        // Relative speed == projectileSpeed -> quadratic 'a' is 0, exercising the linear fallback branch.
        Vector3 shooterPos = Vector3.zero;
        Vector3 targetPos = new Vector3(0f, 0f, 400f);
        Vector3 targetVel = new Vector3(0f, 0f, -200f);

        bool found = TargetIndicator.TryCalculateInterceptPosition(
            shooterPos, Vector3.zero, targetPos, targetVel, 200f, out Vector3 intercept);

        Assert.That(found, Is.True);
        Assert.That(Vector3.Distance(intercept, new Vector3(0f, 0f, 200f)), Is.LessThan(0.05f));
    }
}
