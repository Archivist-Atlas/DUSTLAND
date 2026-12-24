namespace Dustland.Environment
{
    /// <summary>
    /// Extensible contract for ambient animated background events in Western scenes
    /// (tumbleweeds, desert hawks, dust devils, distant riders, etc.).
    /// </summary>
    public interface IAmbientWorldEvent
    {
        string EventName { get; }
        bool IsActive { get; }
        void EnableEvent();
        void DisableEvent();
        void TriggerNow();
    }
}
