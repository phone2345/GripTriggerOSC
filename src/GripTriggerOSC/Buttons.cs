namespace GripTriggerOSC;

/// <summary>The fixed order of the four buttons. Every bool[] of states uses this order.</summary>
static class Buttons
{
    public const int Count = 4;

    public static readonly string[] Names =
        ["LeftTriggerClick", "LeftGripClick", "RightTriggerClick", "RightGripClick"];

    public static readonly string[] DisplayNames = ["左扳機", "左抓握", "右扳機", "右抓握"];

    /// <summary>
    /// Each button is sent to two address sets: the first 4 are VRChat parameters, the last 4 are for other programs.
    /// VRChat sends its parameters back out, so only the second set tells other programs that this program is the source.
    /// </summary>
    public static readonly string[] Addresses =
    [
        .. Names.Select(name => "/avatar/parameters/CtrlInput/" + name),
        .. Names.Select(name => "/CtrlInput/" + name),
    ];

    /// <summary>The button an address belongs to.</summary>
    public static int ButtonOf(int address) => address % Count;
}
