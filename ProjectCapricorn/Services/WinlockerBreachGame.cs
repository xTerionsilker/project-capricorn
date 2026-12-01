using System;
using System.Collections.Generic;

namespace ProjectCapricorn.Services;

public enum BreachStepResult
{
    Ignored,
    Hit,
    RoundCleared,
    GameWon,
    Miss
}

/// <summary>
/// Логика 4-раундовой мини-игры «Взлом матрицы узлов» для разблокировки винлокера.
/// </summary>
public sealed class WinlockerBreachGame
{
    public const int NodeCount = 9;
    private static readonly int[] RoundLengths = [4, 5, 6, 7];

    private readonly Random _random;
    private int _roundIndex;
    private int[] _sequence = [];

    public int CurrentRound => _roundIndex + 1;
    public int TotalRounds => RoundLengths.Length;
    public int InputIndex { get; private set; }
    public bool IsCompleted { get; private set; }
    public IReadOnlyList<int> CurrentSequence => _sequence;

    public WinlockerBreachGame(Random? random = null)
    {
        _random = random ?? Random.Shared;
        GenerateSequenceForCurrentRound();
    }

    public BreachStepResult SubmitNode(int nodeIndex)
    {
        if (IsCompleted || nodeIndex < 0 || nodeIndex >= NodeCount)
            return BreachStepResult.Ignored;

        if (_sequence[InputIndex] != nodeIndex)
        {
            _roundIndex = 0;
            InputIndex = 0;
            GenerateSequenceForCurrentRound();
            return BreachStepResult.Miss;
        }

        InputIndex++;
        if (InputIndex < _sequence.Length)
            return BreachStepResult.Hit;

        if (_roundIndex + 1 >= RoundLengths.Length)
        {
            IsCompleted = true;
            return BreachStepResult.GameWon;
        }

        _roundIndex++;
        InputIndex = 0;
        GenerateSequenceForCurrentRound();
        return BreachStepResult.RoundCleared;
    }

    private void GenerateSequenceForCurrentRound()
    {
        int length = RoundLengths[_roundIndex];
        _sequence = new int[length];
        for (int i = 0; i < length; i++)
        {
            _sequence[i] = _random.Next(NodeCount);
        }
    }
}
