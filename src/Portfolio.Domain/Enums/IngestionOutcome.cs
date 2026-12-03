namespace Portfolio.Domain.Enums;

/// <summary>What was done with a received trade message.</summary>
public enum IngestionOutcome
{
    /// <summary>New external reference.</summary>
    Accepted = 1,

    /// <summary>Later as_of than the latest version.</summary>
    Correction = 2,

    /// <summary>Same external reference and as_of, same payload.</summary>
    Duplicate = 3,

    /// <summary>Earlier as_of than the latest version (stale).</summary>
    Ignored = 4,

    /// <summary>Same external reference and as_of, different payload.</summary>
    Conflict = 5,

    /// <summary>Invalid input.</summary>
    Rejected = 6
}
