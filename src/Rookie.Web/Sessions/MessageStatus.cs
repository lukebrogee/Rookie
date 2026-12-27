namespace Rookie.Web.Sessions;

public enum MessageStatus
{
    Complete,

    /// <summary>Sent to the model, nothing received yet.</summary>
    Waiting,

    Streaming,
    Stopped,
    Failed,
}
