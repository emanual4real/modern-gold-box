using System.Runtime.ExceptionServices;

namespace ModernGoldBox.Core.Combat;

/// <summary>
/// Runs a sequence of steps that can also stop from deep inside a step, where the source's code would draw and wait: <see cref="Pause"/>
/// hands control back to the caller of <see cref="MoveNext"/>, and the next call goes on from there.
/// </summary>
/// <remarks>
/// The steps run on their own thread, which keeps the whole call stack while the caller shows what happened. The two threads take strict
/// turns, so only one of them ever runs and the fight's state needs no locking.
/// </remarks>
public sealed class PausableSteps(IEnumerable<bool> steps) : IDisposable
{
    private readonly SemaphoreSlim toWorker = new(0);
    private readonly SemaphoreSlim toCaller = new(0);
    private Thread? worker;
    private ExceptionDispatchInfo? failure;
    private bool finished;
    private bool abandoned;

    private sealed class Abandoned : Exception;

    /// <summary>True when the last <see cref="MoveNext"/> stopped at a <see cref="Pause"/> rather than at a step of the sequence.</summary>
    public bool Paused { get; private set; }

    /// <summary>Runs to the next step or pause. False once the sequence is over.</summary>
    public bool MoveNext()
    {
        if (finished)
        {
            return false;
        }

        Paused = false;
        if (worker is null)
        {
            worker = new Thread(Run) { IsBackground = true, Name = "Fight" };
            worker.Start();
        }

        toWorker.Release();
        toCaller.Wait();
        failure?.Throw();
        return !finished;
    }

    /// <summary>Called from inside a step: the caller of <see cref="MoveNext"/> goes on until it calls again. Elsewhere it does nothing.</summary>
    public void Pause()
    {
        if (Thread.CurrentThread != worker)
        {
            return;
        }

        Paused = true;
        Yield();
    }

    /// <summary>Drops what is left of the sequence.</summary>
    public void Dispose()
    {
        if (worker is null || finished)
        {
            finished = true;
            return;
        }

        abandoned = true;
        toWorker.Release();
        worker.Join();
    }

    private void Yield()
    {
        toCaller.Release();
        toWorker.Wait();
        if (abandoned)
        {
            throw new Abandoned();
        }
    }

    private void Run()
    {
        try
        {
            toWorker.Wait();
            if (!abandoned)
            {
                foreach (var _ in steps)
                {
                    Yield();
                }
            }
        }
        catch (Abandoned)
        {
        }
        catch (Exception exception)
        {
            failure = ExceptionDispatchInfo.Capture(exception);
        }

        finished = true;
        toCaller.Release();
    }
}
