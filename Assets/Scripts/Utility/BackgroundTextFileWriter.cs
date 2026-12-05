using System;
using System.IO;
using System.Threading.Tasks;

// Only immutable strings cross to the worker; no Unity objects or APIs are used there.
// A burst retains the newest complete snapshot instead of growing a write queue.
public sealed class BackgroundTextFileWriter
{
    readonly object gate = new object();
    Task worker;
    string pendingPath, pendingText;
    bool completed;
    Exception failure;

    public void Enqueue(string path, string text)
    {
        lock (gate)
        {
            pendingPath = path; pendingText = text;
            if (worker == null) worker = Task.Run(Drain);
        }
    }

    void Drain()
    {
        while (true)
        {
            string path, text;
            lock (gate)
            {
                if (pendingPath == null) { worker = null; return; }
                path = pendingPath; text = pendingText;
                pendingPath = null; pendingText = null;
            }
            Exception error = null;
            try
            {
                string temporary = path + ".writing";
                File.WriteAllText(temporary, text);
                // Keep the previous complete save until the new snapshot is ready.
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            catch (Exception exception) { error = exception; }
            lock (gate) { failure = error; completed = true; }
        }
    }

    public void Flush()
    {
        Task active;
        lock (gate) active = worker;
        active?.GetAwaiter().GetResult();
    }

    public bool TryTakeCompletion(out Exception error)
    {
        lock (gate)
        {
            error = failure;
            if (!completed) return false;
            completed = false; failure = null; return true;
        }
    }
}
