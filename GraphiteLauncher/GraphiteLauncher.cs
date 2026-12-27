// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.
// Graphite Launcher publisher: Abhiraj Singh

using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.CommandPalette.Extensions;

namespace GraphiteLauncher;

[Guid("25b4b8d6-a348-45e9-bd2b-3bfe5dab3b56")]
public sealed partial class GraphiteLauncher : IExtension, IDisposable
{
    private readonly GraphiteLauncherCommandsProvider _provider = new();
    private int _stopped;

    public object? GetProvider(ProviderType providerType)
    {
        return providerType switch
        {
            ProviderType.Commands => _provider,
            _ => null,
        };
    }

    // A recycled PowerToys client can release its reference while the
    // independent tray and editor still need the shared provider.
    public void Dispose()
    {
        if (Services.LauncherSession.Current is null) Shutdown();
    }

    internal void SetTaskbar(bool hidden) => _provider.SetTaskbar(hidden);

    internal void Shutdown()
    {
        if (Interlocked.Exchange(ref _stopped, 1) == 0) _provider.Dispose();
    }
}
