namespace Virgil.Core;

public readonly partial record struct CommandRequest
{
    public bool Confirmed { get; init; }
}
