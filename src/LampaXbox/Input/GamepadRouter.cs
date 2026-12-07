using System;
using System.Diagnostics;
using System.Linq;
using Windows.Gaming.Input;
using Windows.UI.Xaml;

namespace LampaXbox.Input
{
    /// <summary>
    /// Polls the Xbox controller and translates it into the same key codes Lampa
    /// already understands on TV platforms. Polling is used instead of UWP key
    /// events because WebView2 owns keyboard focus.
    /// </summary>
    internal sealed class GamepadRouter : IDisposable
    {
        private const string LongScript =
            "window.Lampa&&window.Lampa.Controller&&window.Lampa.Controller.long();";

        private const string SearchScript =
            "window.Lampa&&window.Lampa.Search&&window.Lampa.Search.open();";

        private const string MenuScript =
            "window.Lampa&&window.Lampa.Menu&&window.Lampa.Menu.toggle();";

        private readonly WebViewBridge _bridge;
        private readonly Func<bool> _isError;
        private readonly Action _retry;
        private readonly DispatcherTimer _timer;

        private Gamepad _gamepad;
        private GamepadButtons _lastButtons;
        private Direction _direction = Direction.None;

        private DateTime _nextDirectionRepeat;
        private DateTime _nextLeftSeekRepeat;
        private DateTime _nextRightSeekRepeat;

        private bool _enterDown;
        private bool _backDown;
        private bool _viewDown;
        private bool _leftSeekDown;
        private bool _rightSeekDown;
        private bool _started;

        public GamepadRouter(WebViewBridge bridge, Func<bool> isError, Action retry)
        {
            _bridge = bridge;
            _isError = isError;
            _retry = retry;

            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(33)
            };
            _timer.Tick += Timer_Tick;
        }

        public void Start()
        {
            if (_started) return;
            _started = true;

            Gamepad.GamepadAdded += Gamepad_Added;
            Gamepad.GamepadRemoved += Gamepad_Removed;

            _gamepad = Gamepad.Gamepads.FirstOrDefault();

            if (_gamepad != null)
            {
                _lastButtons = _gamepad.GetCurrentReading().Buttons;
            }

            _timer.Start();
        }

        public void Reset()
        {
            if (_enterDown) Send(13, false);
            if (_backDown) Send(27, false);
            if (_viewDown) Send(10133, false);
            if (_leftSeekDown) Send(177, false);
            if (_rightSeekDown) Send(176, false);

            if (_direction != Direction.None)
            {
                Send(Code(_direction), false);
            }

            _enterDown = false;
            _backDown = false;
            _viewDown = false;
            _leftSeekDown = false;
            _rightSeekDown = false;
            _direction = Direction.None;
            _lastButtons = 0;
        }

        private void Gamepad_Added(object sender, Gamepad e)
        {
            _gamepad = e;
            _lastButtons = e.GetCurrentReading().Buttons;
        }

        private void Gamepad_Removed(object sender, Gamepad e)
        {
            if (ReferenceEquals(_gamepad, e))
            {
                Reset();
                _gamepad = null;
            }
        }

        private void Timer_Tick(object sender, object e)
        {
            var pad = _gamepad ?? Gamepad.Gamepads.FirstOrDefault();

            if (pad == null)
            {
                if (_lastButtons != 0 || _direction != Direction.None)
                {
                    Reset();
                }

                return;
            }

            _gamepad = pad;

            GamepadReading reading;

            try
            {
                reading = pad.GetCurrentReading();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GetCurrentReading failed: " + ex.Message);
                return;
            }

            var current = reading.Buttons;
            var pressed = (GamepadButtons)((uint)current & ~(uint)_lastButtons);
            var released = (GamepadButtons)((uint)_lastButtons & ~(uint)current);
            var now = DateTime.UtcNow;

            HandlePressed(pressed);
            HandleReleased(released);
            HandleDirection(reading, now);
            HandleSeek(current, pressed, released, now);

            _lastButtons = current;
        }

        private void HandlePressed(GamepadButtons pressed)
        {
            if ((pressed & GamepadButtons.A) != 0)
            {
                if (_isError != null && _isError())
                {
                    _retry?.Invoke();
                }
                else
                {
                    _enterDown = true;
                    Send(13, true);
                }
            }

            if ((pressed & GamepadButtons.B) != 0)
            {
                _backDown = true;
                Send(27, true);
            }

            if ((pressed & GamepadButtons.X) != 0)
            {
                _ = _bridge.InvokeAsync(LongScript);
            }

            if ((pressed & GamepadButtons.Y) != 0)
            {
                _ = _bridge.InvokeAsync(SearchScript);
            }

            if ((pressed & GamepadButtons.LeftThumbstick) != 0)
            {
                _ = _bridge.InvokeAsync(LongScript);
            }

            if ((pressed & GamepadButtons.View) != 0)
            {
                _viewDown = true;
                Send(10133, true);
            }

            if ((pressed & GamepadButtons.Menu) != 0)
            {
                _ = _bridge.InvokeAsync(MenuScript);
            }
        }

        private void HandleReleased(GamepadButtons released)
        {
            if ((released & GamepadButtons.A) != 0 && _enterDown)
            {
                _enterDown = false;
                Send(13, false);
            }

            if ((released & GamepadButtons.B) != 0 && _backDown)
            {
                _backDown = false;
                Send(27, false);
            }

            if ((released & GamepadButtons.View) != 0 && _viewDown)
            {
                _viewDown = false;
                Send(10133, false);
            }
        }

        private void HandleSeek(
            GamepadButtons current,
            GamepadButtons pressed,
            GamepadButtons released,
            DateTime now)
        {
            if ((pressed & GamepadButtons.LeftShoulder) != 0)
            {
                _leftSeekDown = true;
                _nextLeftSeekRepeat = now.AddMilliseconds(400);
                Send(177, true);
            }

            if ((released & GamepadButtons.LeftShoulder) != 0 && _leftSeekDown)
            {
                _leftSeekDown = false;
                Send(177, false);
            }

            if ((pressed & GamepadButtons.RightShoulder) != 0)
            {
                _rightSeekDown = true;
                _nextRightSeekRepeat = now.AddMilliseconds(400);
                Send(176, true);
            }

            if ((released & GamepadButtons.RightShoulder) != 0 && _rightSeekDown)
            {
                _rightSeekDown = false;
                Send(176, false);
            }

            if (_leftSeekDown && (current & GamepadButtons.LeftShoulder) != 0 &&
                now >= _nextLeftSeekRepeat)
            {
                _nextLeftSeekRepeat = now.AddMilliseconds(150);
                Send(177, true);
            }

            if (_rightSeekDown && (current & GamepadButtons.RightShoulder) != 0 &&
                now >= _nextRightSeekRepeat)
            {
                _nextRightSeekRepeat = now.AddMilliseconds(150);
                Send(176, true);
            }
        }

        private void HandleDirection(GamepadReading reading, DateTime now)
        {
            var direction = ReadDirection(reading);

            if (direction == _direction)
            {
                if (direction != Direction.None && now >= _nextDirectionRepeat)
                {
                    _nextDirectionRepeat = now.AddMilliseconds(120);
                    Send(Code(direction), true);
                }

                return;
            }

            if (_direction != Direction.None)
            {
                Send(Code(_direction), false);
            }

            _direction = direction;

            if (direction != Direction.None)
            {
                _nextDirectionRepeat = now.AddMilliseconds(350);
                Send(Code(direction), true);
            }
        }

        private static Direction ReadDirection(GamepadReading reading)
        {
            var buttons = reading.Buttons;

            if ((buttons & GamepadButtons.DPadUp) != 0) return Direction.Up;
            if ((buttons & GamepadButtons.DPadDown) != 0) return Direction.Down;
            if ((buttons & GamepadButtons.DPadLeft) != 0) return Direction.Left;
            if ((buttons & GamepadButtons.DPadRight) != 0) return Direction.Right;

            var x = reading.LeftThumbstickX;
            var y = reading.LeftThumbstickY;

            if (Math.Abs(x) < 0.55 && Math.Abs(y) < 0.55)
            {
                return Direction.None;
            }

            if (Math.Abs(x) > Math.Abs(y))
            {
                return x > 0 ? Direction.Right : Direction.Left;
            }

            // Gamepad Y is positive upwards; Lampa's "up" is key code 38.
            return y > 0 ? Direction.Up : Direction.Down;
        }

        private static int Code(Direction direction)
        {
            switch (direction)
            {
                case Direction.Up: return 38;
                case Direction.Down: return 40;
                case Direction.Left: return 37;
                case Direction.Right: return 39;
                default: return 0;
            }
        }

        private void Send(int code, bool isDown)
        {
            if (code == 0 || _bridge == null) return;
            _ = _bridge.SendKeyAsync(code, isDown);
        }

        public void Dispose()
        {
            _timer.Stop();
            _timer.Tick -= Timer_Tick;

            Gamepad.GamepadAdded -= Gamepad_Added;
            Gamepad.GamepadRemoved -= Gamepad_Removed;

            Reset();
            _started = false;
        }

        private enum Direction
        {
            None,
            Up,
            Down,
            Left,
            Right
        }
    }
}
