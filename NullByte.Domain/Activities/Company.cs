using System.Collections.Immutable;

namespace NullByte.Domain.Activities;

public sealed record Company(string Id, ImmutableArray<Career> Careers);
