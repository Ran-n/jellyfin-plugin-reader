/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:18.422890
+ Revised: 	2026/11/30 22:11:18.422890
*/

using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Reader.Update;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.Reader.Api;

/// <summary>The updater, for the plugin's settings page. Administrators only.</summary>
[ApiController]
[Authorize(Policy = "RequiresElevation")]
[Route("Reader/Update")]
[Produces("application/json")]
public class UpdateController : ControllerBase
{
    private readonly UpdateService _updates;

    /// <summary>Initializes a new instance of the <see cref="UpdateController"/> class.</summary>
    /// <param name="updates">The updater.</param>
    public UpdateController(UpdateService updates)
    {
        _updates = updates;
    }

    /// <summary>The version, the status line and what can be done.</summary>
    /// <returns>The state.</returns>
    [HttpGet]
    public ActionResult<UpdateState> Get() => _updates.State();

    /// <summary>Checks now.</summary>
    /// <param name="cancel">Stops the check.</param>
    /// <returns>The state after the check.</returns>
    [HttpPost("Check")]
    public async Task<ActionResult<UpdateState>> Check(CancellationToken cancel)
    {
        await _updates.CheckAsync(cancel).ConfigureAwait(false);
        return _updates.State();
    }

    /// <summary>Downloads, checks and installs the offered version.</summary>
    /// <param name="cancel">Stops the download.</param>
    /// <returns>The state, or 409 with the reason.</returns>
    [HttpPost("Install")]
    public async Task<ActionResult<UpdateState>> Install(CancellationToken cancel)
    {
        var refused = await _updates.InstallAsync(cancel).ConfigureAwait(false);
        return refused is null ? _updates.State() : Conflict(refused);
    }

    /// <summary>Skips the offered version until a newer one.</summary>
    /// <param name="version">The version.</param>
    /// <returns>The state.</returns>
    [HttpPost("Skip")]
    public ActionResult<UpdateState> Skip([FromQuery] string version)
    {
        _updates.Skip(version);
        return _updates.State();
    }

    /// <summary>Offers a skipped version again and checks.</summary>
    /// <param name="cancel">Stops the check.</param>
    /// <returns>The state.</returns>
    [HttpPost("Unskip")]
    public async Task<ActionResult<UpdateState>> Unskip(CancellationToken cancel)
    {
        _updates.Unskip();
        await _updates.CheckAsync(cancel).ConfigureAwait(false);
        return _updates.State();
    }

    /// <summary>Turns the daily check on or off.</summary>
    /// <param name="on">On or off.</param>
    /// <returns>The state.</returns>
    [HttpPost("Automatic")]
    public ActionResult<UpdateState> Automatic([FromQuery] bool on)
    {
        _updates.SetAutomatic(on);
        return _updates.State();
    }
}
