namespace OptimizerPro.Core.Models;

/// <summary>A progress notification for the UI. Fraction is NaN when the work is indeterminate.</summary>
public sealed record ProgressUpdate(string Message, double Fraction = double.NaN)
{
    public bool IsDeterminate => !double.IsNaN(Fraction);
}
