using Luna.Generators;
using Microsoft.Extensions.Logging;

namespace Luna;

/// <summary> A prioritized event storing BCL Action delegates directly. </summary>
[GenerateArities(11, IncludeZeroArity = true)]
public class ActionEvent<T1, TPriority>(string name, ILogger log, IComparer<TPriority>? comparer = null)
    : EventBase(name, log), IDisposable, IScopedService

{
    /// <summary> The comparer to use for the priority values. </summary>
    protected readonly IComparer<TPriority> Comparer = comparer ?? Comparer<TPriority>.Default;

    /// <summary> The list containing the delegates to invoke, ordered by their priority. </summary>
    private (Action<T1> Subscriber, TPriority Priority)[] _subscribers = [];

    /// <summary> Whether the event has any subscribers. </summary>
    public bool HasSubscribers
        => Volatile.Read(ref _subscribers).Length > 0;

    /// <inheritdoc/>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary> Custom disposal function if necessary. </summary>
    /// <param name="disposing"> Whether the disposal is invoked by finalizer or manual call of Dispose. </param>
    protected virtual void Dispose(bool disposing)
        => Clear(ref _subscribers);

    /// <summary> Add a new subscriber to the event. </summary>
    /// <param name="subscriber"> The subscriber to add. If a delegate comparing equal to this is already subscribed to the event, it will be moved according to the new priority, but not added in duplicate. </param>
    /// <param name="priority"> The priority used to order the subscribers of this event. </param>
    public virtual void Subscribe(Action<T1> subscriber, TPriority priority)
        => Subscribe(ref _subscribers, subscriber, priority, Comparer);

    /// <summary> Remove an existing subscriber from the event. </summary>
    /// <param name="subscriber"> The subscriber to remove. The first delegate found that compares equal to this is removed. If none is found, nothing is done. </param>
    public virtual void Unsubscribe(Action<T1> subscriber)
        => Unsubscribe(ref _subscribers, subscriber);

    /// <summary> Invoke the event for all subscribers in order of priority. </summary>
    /// <remarks> Exceptions thrown by subscribers are logged and do not prevent subsequent subscribers from being invoked. </remarks>
    public virtual void Invoke(T1 a1)
    {
        var delegates = Volatile.Read(ref _subscribers);
        foreach (var (subscriber, _) in delegates)
        {
            try
            {
                subscriber.Invoke(a1);
            }
            catch (Exception ex)
            {
                Log.LogError(ex, "[{Event:l}] Exception thrown during invocation.", Name);
            }
        }
    }
}



