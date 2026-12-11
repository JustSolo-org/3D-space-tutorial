using NUnit.Framework;
using UnityEngine;

public class PIDControllerTests
{
    [Test]
    public void UpdateError_FirstFrameHasNoDerivativeKick()
    {
        var pid = new PIDController();

        float output = pid.UpdateError(0.02f, 1.0f);

        // Default Kp = 0.85, Ki = 0, Kd = 0.16; frame 1 must be P-only (0.85).
        Assert.That(output, Is.EqualTo(0.85f).Within(0.001f));
    }

    [Test]
    public void UpdateError_AppliesDerivativeDampingOnChangingError()
    {
        var pid = new PIDController();

        pid.UpdateError(0.02f, 1.0f);
        float frame2 = pid.UpdateError(0.02f, 0.98f);

        // P = 0.85 * 0.98 = 0.833; errorRate = (0.98 - 1.0) / 0.02 = -1.0; D = 0.16 * -1.0 = -0.16.
        // Without the ErrorRateOfChange fix, D was 0 and output stayed at 0.833.
        Assert.That(frame2, Is.EqualTo(0.673f).Within(0.002f));
        Assert.That(frame2, Is.LessThan(0.833f));
    }

    [Test]
    public void UpdateError_ClampsOutputToMinAndMax()
    {
        var pid = new PIDController();

        float high = pid.UpdateError(0.02f, 10f);
        pid.Reset();
        float low = pid.UpdateError(0.02f, -10f);

        Assert.That(high, Is.EqualTo(1f).Within(0.0001f));
        Assert.That(low, Is.EqualTo(-1f).Within(0.0001f));
    }

    [Test]
    public void Reset_ClearsDerivativeHistory()
    {
        var pid = new PIDController();
        pid.UpdateError(0.02f, 1.0f);

        pid.Reset();
        float afterReset = pid.UpdateError(0.02f, 0.5f);

        // Must behave like frame 1 (P-only = 0.85 * 0.5 = 0.425), with no derivative kick from 1.0f.
        Assert.That(afterReset, Is.EqualTo(0.425f).Within(0.001f));
    }

    [Test]
    public void Update_ZeroOrNegativeDeltaTime_ReturnsZero()
    {
        var pid = new PIDController();

        Assert.That(pid.UpdateError(0f, 1f), Is.EqualTo(0f));
        Assert.That(pid.UpdateError(-0.02f, 1f), Is.EqualTo(0f));
    }
}
