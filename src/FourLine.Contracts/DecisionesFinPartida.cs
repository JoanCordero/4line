namespace FourLine.Contracts;

public static class DecisionesFinPartida
{
    public const string Revancha = "REVANCHA";

    public const string Menu = "MENU";

    public const string Siguiente = "SIGUIENTE";
}

public sealed record DecisionFinPartidaRequest(
    string Decision);