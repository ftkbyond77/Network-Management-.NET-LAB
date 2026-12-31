using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetworkManagement.API.Security;
using NetworkManagement.Application.Interfaces;
using NetworkManagement.Application.Validators;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Exceptions;

namespace NetworkManagement.API.Controllers;

[Route("api/v1/devices")]
public class DevicesController(IDeviceRepository devices) : PlatformController
{
    [HttpGet]
    public Task<List<NetworkDevice>> GetAll(CancellationToken cancellationToken) => devices.GetAllAsync(cancellationToken);

    [HttpGet("{id:int}/history")]
    public Task<List<DeviceCheck>> History(
        int id, [Range(1, 1440)] int minutes = 60, CancellationToken cancellationToken = default) =>
        devices.GetHistoryAsync(id, DateTime.UtcNow.AddMinutes(-minutes), cancellationToken);

    [HttpPost]
    [Authorize(Policy = Policies.Operator)]
    public async Task<ActionResult<NetworkDevice>> Create(CreateDeviceRequest request, CancellationToken cancellationToken)
    {
        await ValidateAsync(request, cancellationToken);

        if (await devices.GetByIpAddressAsync(request.IpAddress, cancellationToken) is not null)
            throw new ConflictException($"There is already a device with the address {request.IpAddress}.");

        var device = new NetworkDevice
        {
            IpAddress = request.IpAddress,
            Name = request.Name.Trim(),
            DeviceType = request.DeviceType.Trim()
        };
        await devices.AddAsync(device, cancellationToken);
        await AuditAsync("AddDevice", $"{device.Name} ({device.IpAddress})", cancellationToken);
        return Created($"api/v1/devices/{device.Id}", device);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = Policies.Operator)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        if (!await devices.DeleteAsync(id, cancellationToken))
            throw new NotFoundException("Device not found.");

        await AuditAsync("DeleteDevice", $"Device {id}", cancellationToken);
        return NoContent();
    }
}
