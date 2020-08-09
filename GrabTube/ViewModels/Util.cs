using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace GrabTube.ViewModels
{
    //public static class Util
    //{
    //    /// <summary>
    //    /// https://weblog.west-wind.com/posts/2014/Sep/27/Capturing-Performance-Counter-Data-for-a-Process-by-Process-Id
    //    /// </summary>
    //    public class ProcessCpuCounter
    //    {
    //        public static PerformanceCounter GetPerfCounterForProcessId(int processId, string processCounterName = "% Processor Time")
    //        {
    //            var process = Process.GetProcessById(processId);
    //            string processName = Path.GetFileNameWithoutExtension(process.ProcessName);

    //            PerformanceCounterCategory[] categories = PerformanceCounterCategory.GetCategories();

    //            var desiredCategories = new HashSet<string> { "Process", "Memory" };

    //            foreach (var category in categories)
    //            {

    //                if (desiredCategories.Contains(category.CategoryName))
    //                {
    //                    PerformanceCounter[] counters;
    //                    try
    //                    {
    //                        counters = category.GetCounters(processName);
    //                    }
    //                    catch (Exception)
    //                    {
    //                        counters = category.GetCounters();
    //                    }

    //                    foreach (var counter in counters.Where(k => k.CounterName == processCounterName))
    //                    {
    //                        counter.
    //                        // if (counter.)
    //                        if (counter.CounterName == processCounterName)
    //                        {
    //                            return counter;
    //                        }
    //                        else
    //                        {
    //                            counter.Dispose();
    //                        }
    //                    }
    //                }
    //            }
    //            return null;
    //        }
    //    }

    //    //    public static PerformanceCounter GetInstanceNameForProcessId(int processId)
    //    //    {
    //    //        var process = Process.GetProcessById(processId);
    //    //        string processName = Path.GetFileNameWithoutExtension(process.ProcessName);

    //    //        var categories = PerformanceCounterCategory.GetCategories().SelectMany(k => k.GetInstanceNames());
    //    //        foreach (var category in categories)
    //    //        {
    //    //            category.

    //    //            string[] instanceNames = category.GetInstanceNames();
    //    //            foreach (string instanceName in instanceNames)
    //    //            {

    //    //            }
    //    //                PerformanceCounter[] counters = category.GetCounters(instanceName);
    //    //        }


    //    //        PerformanceCounterCategory cat = new PerformanceCounterCategory("Process");
    //    //        string[] instances = cat.GetInstanceNames()
    //    //            .Where(inst => inst.StartsWith(processName))
    //    //            .ToArray();

    //    //        PerformanceCounterCategory cat = new PerformanceCounterCategory("Process");
    //    //        PerformanceCounter[] counters = cat
    //    //            .Where(inst => inst.StartsWith(processName))
    //    //            .GetCounters(processName);
    //    //        foreach (string instance in instances)
    //    //        {
    //    //            var cnt = new PerformanceCounter("Process",
    //    //                "ID Process", instance, true);



    //    //            int val = (int)cnt.RawValue;
    //    //                if (val == processId)
    //    //                {
    //    //                    return cnt;
    //    //                }
    //    //        }
    //    //        return null;
    //    //    }
    //    //}

    //    public class Usage
    //    {
    //        public double CPU { get; set; }
    //        public double RAM { get; set; }
    //    }
    //    //public static Usage GetUsage(int pid)
    //    //{
    //    //    try
    //    //    {
    //    //        using (var cpu = ProcessCpuCounter.GetPerfCounterForProcessId(pid, "% Processor Time"))
    //    //        {
    //    //            using (var ram = ProcessCpuCounter.GetPerfCounterForProcessId(pid, "Private Bytes"))
    //    //            {
    //    //                // Getting first initial values
    //    //                cpu.NextValue();
    //    //                ram.NextValue();

    //    //                // Creating delay to get correct values of CPU usage during next query
    //    //                Thread.Sleep(500);

    //    //                Usage result = new Usage() { CPU = Math.Round(cpu.NextValue() / Environment.ProcessorCount, 2), RAM = Math.Round(ram.NextValue() / 1024 / 1024, 2) };
    //    //                return result;
    //    //            }
    //    //        }
    //    //    }
    //    //    catch { }
    //    //    return null;
    //    //}
    //}
    public class RelayCommand2<T> : ICommand
    {
        private readonly Action<T> _execute;
        private readonly Func<T, bool> _canExecute;

        public event EventHandler? CanExecuteChanged;

        public RelayCommand2(Action<T> execute, Func<T, bool> canExecute)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        public RelayCommand2(Action<T> execute)
            : this(execute, _ => true)
        {
        }

        public bool CanExecute(object? parameter)
        {
            return _canExecute(parameter != null ? (T)parameter : default);
        }

        public void Execute(object? parameter)
        {
            _execute(parameter != null ? (T)parameter : default);
        }

        public void RaiseCanExecuteChanged()
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    public class RelayCommand2 : ICommand
    {
        private readonly Action _execute;
        private readonly Func<bool> _canExecute;

        public event EventHandler? CanExecuteChanged;

        public RelayCommand2(Action execute, Func<bool> canExecute)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        public RelayCommand2(Action execute)
            : this(execute, () => true)
        {
        }

        public bool CanExecute(object? parameter)
        {
            return _canExecute();
        }

        public void Execute(object? parameter)
        {
            _execute();
        }

        public void RaiseCanExecuteChanged()
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    public abstract class ViewModelBase : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void RaisePropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (!Equals(field, value))
            {
                field = value;
                RaisePropertyChanged(propertyName);
            }
        }
    }
}
