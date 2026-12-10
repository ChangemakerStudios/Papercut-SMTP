// Papercut
//
// Copyright © 2008 - 2012 Ken Robertson
// Copyright © 2013 - 2026 Jaben Cargman
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.


using Velopack;
using Velopack.Sources;

namespace Papercut.Desktop;

/// <summary>
/// Velopack updates from GitHub releases, on the channel this build was packed with
/// (win-x64-stable, win-x64-dev, ...). Updates download in the background; the user
/// restarts from the tray, or they are applied when Papercut exits.
/// </summary>
internal sealed class ShellUpdater
{
    public const string RepositoryUrl = "https://github.com/ChangemakerStudios/Papercut-SMTP";

    internal static readonly TimeSpan CheckInterval = TimeSpan.FromHours(4);

    // Task.Delay doesn't count time asleep on Windows, so a single long delay
    // stretched to days on a laptop that sleeps. Wake often and measure the
    // interval on the wall clock instead; this also catches up soon after wake.
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(10);

    private readonly UpdateManager? _manager;

    // A manual check and the timer running together each downloaded the update
    // and one failed on the other's file.
    private readonly SemaphoreSlim _checkLock = new(1, 1);

    private DateTime _lastCheckUtc = DateTime.MinValue;

    public ShellUpdater()
    {
        try
        {
            // PAPERCUT_UPDATE_SOURCE: a local releases folder, for testing the update flow
            var localSource = Environment.GetEnvironmentVariable("PAPERCUT_UPDATE_SOURCE");

            // prerelease: true lets -dev channels see their builds; a stable channel's
            // releases.<channel>.json only exists on stable releases, so it is unaffected
            IUpdateSource source = string.IsNullOrWhiteSpace(localSource)
                ? new GithubSource(RepositoryUrl, null, true)
                : new SimpleFileSource(new DirectoryInfo(localSource));

            _manager = new UpdateManager(source);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Update manager unavailable");
        }
    }

    public event Action? UpdateReady;

    public bool IsInstalled => _manager?.IsInstalled == true;

    public string? CurrentVersion => _manager?.CurrentVersion?.ToString();

    public VelopackAsset? PendingUpdate { get; private set; }

    public void StartChecking(CancellationToken token)
    {
        if (!IsInstalled)
        {
            Log.Information("Not a Velopack install -- update checks are off");
            return;
        }

        _ = Task.Run(
            async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(30), token);

                while (!token.IsCancellationRequested)
                {
                    if (PendingUpdate == null && IsCheckDue(_lastCheckUtc, DateTime.UtcNow))
                        await CheckAsync();

                    await Task.Delay(PollInterval, token);
                }
            },
            token);
    }

    internal static bool IsCheckDue(DateTime lastCheckUtc, DateTime nowUtc) =>
        // a clock set backwards counts as due, rather than waiting it out
        nowUtc - lastCheckUtc >= CheckInterval || nowUtc < lastCheckUtc;

    public async Task<UpdateCheckResult> CheckAsync()
    {
        if (_manager == null || !IsInstalled) return UpdateCheckResult.NotInstalled;

        await _checkLock.WaitAsync();

        try
        {
            return await CheckLockedAsync();
        }
        finally
        {
            _checkLock.Release();
        }
    }

    private async Task<UpdateCheckResult> CheckLockedAsync()
    {
        if (PendingUpdate != null) return UpdateCheckResult.Ready;

        _lastCheckUtc = DateTime.UtcNow;

        try
        {
            var update = await _manager!.CheckForUpdatesAsync();

            if (update == null)
            {
                Log.Information("Papercut {Version} is up to date", CurrentVersion);
                return UpdateCheckResult.UpToDate;
            }

            Log.Information("Downloading update {Version}", update.TargetFullRelease.Version);

            await _manager.DownloadUpdatesAsync(update);

            PendingUpdate = update.TargetFullRelease;
            UpdateReady?.Invoke();

            return UpdateCheckResult.Ready;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Update check failed");
            return UpdateCheckResult.Failed;
        }
    }

    /// <summary>
    /// Restarts into the downloaded update. The caller stops the desktop service first.
    /// </summary>
    public void ApplyAndRestart()
    {
        if (_manager == null || PendingUpdate == null) return;

        Log.Information("Restarting to apply update {Version}", PendingUpdate.Version);
        _manager.ApplyUpdatesAndRestart(PendingUpdate);
    }

    /// <summary>
    /// On a normal exit, applies a downloaded update after the process ends.
    /// </summary>
    public void ApplyOnExit()
    {
        if (_manager == null || PendingUpdate == null) return;

        try
        {
            _manager.WaitExitThenApplyUpdates(PendingUpdate, silent: true, restart: false);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Unable to schedule the update for exit");
        }
    }
}

internal enum UpdateCheckResult
{
    NotInstalled,
    UpToDate,
    Ready,
    Failed
}
