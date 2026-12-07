using System;
using System.Collections.Generic;
using FlaxEngine;
using FlaxMcpBridge;

namespace Game;

/// <summary>
/// The script that the live acceptance run (tools/live_acceptance.py) reads, writes and calls: a counter, a nested
/// settings struct, a method and the game command <c>echo</c>.
/// </summary>
public class AcceptanceProbe : Script
{
    /// <summary>A number that the run reads and writes (editor_get_member, editor_set_member).</summary>
    public int Counter;

    /// <summary>A struct that the run writes through a dotted path (Settings.Speed).</summary>
    public ProbeSettings Settings;

    /// <summary>The command registrations of this script while it is enabled.</summary>
    private readonly List<GameCommandRegistration> _registrations = new();

    /// <summary>Adds a value to <see cref="Counter"/> and returns the new count (editor_invoke_method).</summary>
    /// <param name="amount">The value to add.</param>
    /// <returns>The counter after the addition.</returns>
    public int Add(int amount)
    {
        Counter += amount;
        return Counter;
    }

    /// <inheritdoc />
    public override void OnEnable()
    {
        _registrations.Add(GameCommands.Register("echo", "Returns its argument. Argument: any text.", arg => "echo:" + arg));
    }

    /// <inheritdoc />
    public override void OnDisable()
    {
        foreach (var registration in _registrations)
            registration.Dispose();
        _registrations.Clear();
    }
}

/// <summary>A small settings struct for the dotted-path writes.</summary>
public struct ProbeSettings
{
    /// <summary>A speed in metres a second.</summary>
    public float Speed;
}
