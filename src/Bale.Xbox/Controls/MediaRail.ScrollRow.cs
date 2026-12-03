#if DEBUG_SERVER
using Bale.Core.Browse;

namespace Bale.Xbox.Controls;

public sealed partial class MediaRail
{
    /// <summary>The layout v2 slots this rail uses (null in layout v1), for bale-debug.sh scroll-row.</summary>
    internal RailSlotLayout? DebugLayoutV2Slots => _v2Slots;
}
#endif
