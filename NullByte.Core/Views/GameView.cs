namespace NullByte.Core.Views;

public sealed record GameView(PlayerView Player);

public sealed record PlayerView(decimal Money);
