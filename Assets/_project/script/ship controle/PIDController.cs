using System;
using Sirenix.OdinInspector;
using UnityEngine;

[Serializable]
public class PIDController 
{
    public enum DerivativeMeasurement
    {
        Velocity,
        ErrorRateOfChange
    }

    [BoxGroup("PID Parameters")] [SerializeField]
    float 
        _proportionalGain = 0.85f, 
        _integralGain = 0f, 
        _derivativeGain = 0.16f,
        _minOutput = -1f,
        _maxOutput = 1f,
        _integralSaturation = 1f;

    [BoxGroup("PID Parameters")] [SerializeField]
    DerivativeMeasurement _derivativeMeasurement = DerivativeMeasurement.ErrorRateOfChange;

    [BoxGroup("PID Parameters")] [SerializeField]
    private bool _enablePid = true;

    public float _lastValue, _lastError, _integrationStored, _velocity;
    private bool _derivativeInitialized;

    public void Reset()
    {
        _lastValue = 0f;
        _lastError = 0f;
        _integrationStored = 0f;
        _velocity = 0f;
        _derivativeInitialized = false;
    }

    /// <summary>
    /// Updates the PID using a pre-computed error signal and ErrorRateOfChange derivative damping.
    /// Use this when no separate process measurement exists (instead of passing currentValue = 0 with Velocity mode).
    /// </summary>
    public float UpdateError(float deltaTime, float error)
    {
        return UpdateInternal(deltaTime, 0f, error, forceErrorDerivative: true);
    }

    public float Update(float deltaTime, float currentValue, float targetValue)
    {
        return UpdateInternal(deltaTime, currentValue, targetValue, forceErrorDerivative: false);
    }

    private float UpdateInternal(float deltaTime, float currentValue, float targetValue, bool forceErrorDerivative)
    {
        if (!_enablePid) return 0f;
        if (deltaTime <= 0) return 0f;

        float error = targetValue - currentValue;

        //calculate P term
        float P = _proportionalGain * error;

        //calculate I term
        _integrationStored = Mathf.Clamp(_integrationStored + (error * deltaTime), -_integralSaturation, _integralSaturation);
        float I = _integralGain * _integrationStored;

        //calculate both D terms
        float errorRateOfChange = (error - _lastError) / deltaTime;
        _lastError = error;

        float valueRateOfChange = (currentValue - _lastValue) / deltaTime;
        _lastValue = currentValue;
        _velocity = valueRateOfChange;

        //choose D term to use
        float deriveMeasure = 0;

        if (_derivativeInitialized) 
        {
            if (!forceErrorDerivative && _derivativeMeasurement == DerivativeMeasurement.Velocity) {
                deriveMeasure = -valueRateOfChange;
            } else {
                deriveMeasure = errorRateOfChange;
            }
        } 
        else 
        {
            _derivativeInitialized = true;
        }

        float D = _derivativeGain * deriveMeasure;

        float result = P + I + D;

        return Mathf.Clamp(result, _minOutput, _maxOutput);
    }    
}
