namespace Besper.Lod.Desktop;

public enum SetupStage { Source, Output, Rules, Options }

// No filesystem writes: this only controls which part of a new operation is available.
public sealed class SetupFlow
{
    public SetupStage Active { get; private set; }
    public SetupStage Unlocked { get; private set; }
    public bool ResultsVisible { get; private set; }
    public bool CanStart => Unlocked == SetupStage.Options && !ResultsVisible;
    public void Reset() { Active = Unlocked = SetupStage.Source; ResultsVisible = false; }
    public void Edit(SetupStage stage)
    {
        if (ResultsVisible || stage > Unlocked) return;
        Active = Unlocked = stage;
    }
    public void Visit(SetupStage stage)
    {
        if (!ResultsVisible && stage <= Unlocked) Active = stage;
    }
    public void Continue(SetupStage stage)
    {
        if (ResultsVisible || stage > Unlocked || stage == SetupStage.Options)
            throw new InvalidOperationException("The setup step is not available.");
        Active = Unlocked = stage + 1;
    }
    public void Begin()
    {
        if (!CanStart) throw new InvalidOperationException("Complete setup before starting.");
        ResultsVisible = true;
    }
    public void OpenReport() => ResultsVisible = true;
}
