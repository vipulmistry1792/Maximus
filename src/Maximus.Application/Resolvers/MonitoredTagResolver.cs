using Maximus.Configuration;
using Maximus.Core.Abstractions;

namespace Maximus.Application.Resolvers;

/// <summary>Maps JSON tag options for a server into provider-ready MonitoredTag records.</summary>
public static class MonitoredTagResolver
{
    public static IReadOnlyList<MonitoredTag> Resolve(OpcServerOptions server)
    {
        var list = new List<MonitoredTag>();

        foreach (var device in server.Devices.Where(d => d.Enabled))
        {
            foreach (var tag in device.Tags.Where(t => t.Enabled))
            {
                list.Add(new MonitoredTag(
                    device.DeviceId,
                    tag.TagName,
                    tag.NodeId,
                    tag.Mode,
                    tag.SamplingIntervalMs,
                    tag.PublishingIntervalMs,
                    tag.Deadband,
                    tag.QueueSize,
                    tag.DataType));
            }
        }

        return list;
    }
}
