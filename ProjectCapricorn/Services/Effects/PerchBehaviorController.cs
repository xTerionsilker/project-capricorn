namespace ProjectCapricorn.Services;

internal enum PerchState { Free, Settling, Perched, TransitioningPose, Slipped, Returning, Suspended }
internal enum PerchSlipReason { Silent, Edge, Dragged }

internal sealed class PerchBehaviorController(Random random)
{
    public PerchState State { get; private set; }
    public PerchSlipReason Reason { get; private set; }
    public long Due { get; private set; }
    public int Attempts { get; private set; }
    private PerchState _beforePause;
    private long _pausedAt;

    public IEnumerable<CapriPerchPose> Candidates(CapriPerchPose? exclude = null)
    {
        var poses = CapriPerchCalculator.Poses.ToArray();
        random.Shuffle(poses);
        foreach (var pose in poses)
            if (pose != exclude) yield return pose;
    }

    public void Reset()
    {
        State = PerchState.Free;
        Attempts = 0;
        Reason = PerchSlipReason.Silent;
        Due = 0;
    }

    public void Land(long now, bool shift = false)
    {
        State = shift ? PerchState.TransitioningPose : PerchState.Settling;
        Due = now + 280;
        Attempts = 0;
    }

    public void Rest(long now)
    {
        State = PerchState.Perched;
        Due = now + random.Next(25000, 55001);
    }

    public void Suspend(bool pause, long now)
    {
        if (State == PerchState.Free || pause == (State == PerchState.Suspended)) return;
        if (pause)
        {
            _beforePause = State;
            _pausedAt = now;
            State = PerchState.Suspended;
        }
        else
        {
            State = _beforePause;
            Due += now - _pausedAt;
        }
    }

    public void Slip(PerchSlipReason reason, long now)
    {
        if (State is PerchState.Free or PerchState.Slipped or PerchState.Suspended) return;
        if (Attempts >= 3) { Reset(); return; }
        State = PerchState.Slipped;
        Reason = reason;
        Due = now + random.Next(3000, 7501);
    }

    public bool BeginReturn(long now)
    {
        if (State != PerchState.Slipped || now < Due) return false;
        Due = now;
        Attempts++;
        State = PerchState.Returning;
        return true;
    }
}
