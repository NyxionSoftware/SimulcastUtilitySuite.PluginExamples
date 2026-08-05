using System.Windows.Input;

namespace ExamplePlugin.Commands
{
    public sealed class RelayCommand : ICommand
    {
        private readonly Action _execute;
        private readonly Func<bool>? _canExecute;

        public event EventHandler? CanExecuteChanged;

        public RelayCommand(Action execute, Func<bool>? canExecute = null)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

        public void Execute(object? parameter) => _execute();

        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    public sealed class RelayCommand<T> : ICommand
    {
        private readonly Action<T?> _execute;

        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public RelayCommand(Action<T?> execute)
        {
            _execute = execute;
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => _execute(parameter is T value ? value : default);
    }

    public sealed class AsyncRelayCommand : ICommand
    {
        private readonly Func<CancellationToken, Task> _execute;
        private readonly Func<bool>? _canExecute;
        private readonly Action<Exception>? _onException;
        private readonly CancellationToken _cancellationToken;
        private bool _isRunning;

        public event EventHandler? CanExecuteChanged;

        public AsyncRelayCommand(Func<CancellationToken, Task> execute, Func<bool>? canExecute = null, Action<Exception>? onException = null, CancellationToken cancellationToken = default)
        {
            _execute = execute;
            _canExecute = canExecute;
            _onException = onException;
            _cancellationToken = cancellationToken;
        }

        public bool CanExecute(object? parameter) => !_isRunning && (_canExecute?.Invoke() ?? true);

        public async void Execute(object? parameter)
        {
            if (!CanExecute(parameter))
                return;

            _isRunning = true;
            NotifyCanExecuteChanged();

            try
            {
                await _execute(_cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Cancellation is a normal completion path for plugin work.
            }
            catch (Exception ex)
            {
                _onException?.Invoke(ex);
            }
            finally
            {
                _isRunning = false;
                NotifyCanExecuteChanged();
            }
        }

        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    public sealed class AsyncRelayCommand<T> : ICommand
    {
        private readonly Func<T?, CancellationToken, Task> _execute;
        private readonly Action<Exception>? _onException;
        private readonly CancellationToken _cancellationToken;
        private bool _isRunning;

        public event EventHandler? CanExecuteChanged;

        public AsyncRelayCommand(Func<T?, CancellationToken, Task> execute, Action<Exception>? onException = null, CancellationToken cancellationToken = default)
        {
            _execute = execute;
            _onException = onException;
            _cancellationToken = cancellationToken;
        }

        public bool CanExecute(object? parameter) => !_isRunning && parameter is T;

        public async void Execute(object? parameter)
        {
            if (!CanExecute(parameter))
                return;

            _isRunning = true;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);

            try
            {
                await _execute((T?)parameter, _cancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _onException?.Invoke(ex);
            }
            finally
            {
                _isRunning = false;
                CanExecuteChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
