using SeaBattle.Ships;
using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using static SeaBattle.Ships.Ship;
using Orientation = SeaBattle.Ships.Orientation;


namespace SeaBattle
{
    public partial class GameWindow : Window
    {
        private const int CellSize = 35;
        private const int GridSize = 10;
        private int _timeRemaining;
        private int _returnTimeRemaining = 30;
        private bool _myTurn = false;
        private bool _gameStarted = false;
        private bool _isClosingFromButton = false;
        private bool _isSetupComplete;
        private string _username;
        private string _opponentName;

        private Client _client;
        private Button readyButton;
        private TextBlock statusBox;
        private DispatcherTimer _turnTimer;
        private DispatcherTimer _returnToMenuTimer;
        private TextBlock _returnTimerText;

        private Orientation shipOrientation = Orientation.Horizontal;
        private List<Ship> _placedShips = new List<Ship>();
        private Dictionary<ShipTypes, int> _remainingShips = new Dictionary<ShipTypes, int>();

        public GameWindow(Client client, string username)
        {
            InitializeComponent();
            InitializeTimer();
            InitializeShipPanel();
            InitializeGrids();

            this._client = client;
            this._username = username;
            PlayerName.Text = username;
            client.MessageReceived += OnMessageReceived;
        }

        private void InitializeTimer()
        {
            _turnTimer = new DispatcherTimer();
            _turnTimer.Interval = TimeSpan.FromSeconds(1);
            _turnTimer.Tick += TurnTimer_Tick;

            _returnToMenuTimer = new DispatcherTimer();
            _returnToMenuTimer.Interval = TimeSpan.FromSeconds(1);
            _returnToMenuTimer.Tick += ReturnToMenuTimer_Tick;
        }

        private void InitializeShipPanel()
        {
            var shipTypes = new List<Ship>
            {
                new Battleship(),
                new Cruiser(),
                new Destroyer(),
                new Boat()
            };

            ShipPanel.Children.Clear();

            _remainingShips = new Dictionary<ShipTypes, int>
            {
                { ShipTypes.Battleship, 1 },
                { ShipTypes.Cruiser, 2 },
                { ShipTypes.Destroyer, 3 },
                { ShipTypes.Boat, 4 }
            };

            readyButton = new Button
            {
                Content = "Ready",
                Margin = new Thickness(5),
                Padding = new Thickness(10),
                Background = new SolidColorBrush(Colors.Gray),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Height = 30,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 14,
                IsEnabled = false,
            };

            readyButton.Click += ReadyButton_Click;
            ShipPanel.Children.Add(readyButton);

            var rotateButton = new Button
            {
                Content = "Turn the ships",
                Margin = new Thickness(5),
                Padding = new Thickness(10),
                Background = new SolidColorBrush(Color.FromRgb(0, 149, 255)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 14,
                Height = 30,
            };

            rotateButton.Click += Rotate_Click;
            ShipPanel.Children.Add(rotateButton);

            statusBox = new TextBlock
            {
                Margin = new Thickness(10),
                FontSize = 16,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            ShipPanel.Children.Add(statusBox);

            foreach (var ship in shipTypes)
            {
                _remainingShips[ship.Type] = ship.MaxCount;
                for (int i = 0; i < ship.MaxCount; i++)
                {
                    CreateShipControl(ship);
                }
            }
        }

        private void UpdateShipPanel(ShipTypes type)
        {
            var shipControl = ShipPanel.Children
                .OfType<Border>()
                .Where(b => b.Tag is ShipTypes)
                .FirstOrDefault(b => (ShipTypes)b.Tag == type && b.Visibility == Visibility.Visible);

            if (shipControl != null)
            {
                shipControl.Visibility = Visibility.Collapsed;
            }
        }

        private void InitializeGrids()
        {
            void InitGrid(UniformGrid grid, bool isMyGrid)
            {
                grid.Rows = GridSize;
                grid.Columns = GridSize;
                grid.Background = new SolidColorBrush(Color.FromRgb(40, 40, 40));

                for (int i = 0; i < GridSize * GridSize; i++)
                {
                    var cell = new Border
                    {
                        Width = CellSize,
                        Height = CellSize,
                        BorderBrush = Brushes.Gray,
                        BorderThickness = new Thickness(0.5),
                        Background = new SolidColorBrush(Colors.Transparent),
                        Tag = CellState.Empty
                    };

                    if (isMyGrid)
                    {
                        cell.MouseEnter += MyCell_MouseEnter;
                        cell.MouseLeave += MyCell_MouseLeave;
                    }
                    else
                    {
                        cell.MouseLeftButtonDown += EnemyCell_Click;
                        cell.MouseEnter += EnemyCell_MouseEnter;
                        cell.MouseLeave += EnemyCell_MouseLeave;
                    }

                    grid.Children.Add(cell);
                }
            }

            InitGrid(MyGrid, true);
            InitGrid(EnemyGrid, false);
            EnemyGrid.IsHitTestVisible = false;
        }

        private void StartTurnTimer()
        {
            _timeRemaining = 30;
            TimerProgress.Value = _timeRemaining;
            _turnTimer.Start();
        }

        private void StopTurnTimer()
        {
            _turnTimer.Stop();
            TimerProgress.Value = 30;
        }

        private void CreateShipControl(Ship ship)
        {
            var sizeMultipliers = new Dictionary<ShipTypes, double>
            {
                { ShipTypes.Battleship, 2.3 }, 
                { ShipTypes.Cruiser, 1.7 },    
                { ShipTypes.Destroyer, 1.3 },   
                { ShipTypes.Boat, 1 }        
            };

            double multiplier = sizeMultipliers[ship.Type];

            string iconPath = $"/Resources/Ships/{ship.Type.ToString().ToLower()}.png";

            var shipControl = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center, 
                VerticalAlignment = VerticalAlignment.Center,
                Width = ship.Size * CellSize * multiplier,
                Height = CellSize * multiplier,
                Background = Brushes.Transparent,
                CornerRadius = new CornerRadius(4),
                Margin = new Thickness(5),
                Tag = ship.Type,
                Cursor = Cursors.Hand,
                Child = new Image
                {
                    Source = new BitmapImage(new Uri(iconPath, UriKind.RelativeOrAbsolute)),
                    Stretch = Stretch.Uniform,
                }
            };

            shipControl.MouseEnter += (s, e) =>
            {
                shipControl.Effect = new DropShadowEffect
                {
                    Color = Colors.White,
                    BlurRadius = 10,
                    Opacity = 0.3
                };
            };

            shipControl.MouseLeave += (s, e) =>
            {
                shipControl.Effect = null;
            };

            shipControl.MouseDown += ShipControl_MouseDown;
            ShipPanel.Children.Add(shipControl);
        }

        private bool PlaceShip(int x, int y, ShipTypes shipType, Orientation orientation)
        {
            if (_remainingShips[shipType] <= 0)
            {
                return false;
            }

            var ship = CreateShip(shipType);
            var positions = new List<CellPosition>();
            bool isValid = true;

            for (int i = 0; i < ship.Size; i++)
            {
                int cx = orientation == Orientation.Horizontal ? x + i : x;
                int cy = orientation == Orientation.Vertical ? y + i : y;

                if (!IsPositionValid(cx, cy))
                {
                    isValid = false;
                    break;
                }
            }

            if (!isValid)
            {
                return false;
            }

            for (int i = 0; i < ship.Size; i++)
            {
                int cx = orientation == Orientation.Horizontal ? x + i : x;
                int cy = orientation == Orientation.Vertical ? y + i : y;

                positions.Add(new CellPosition(cx, cy));
                UpdateCell(MyGrid, cx, cy, CellState.Ship);

                var cell = MyGrid.Children[cy * GridSize + cx] as Border;
                cell.Child = new Rectangle
                {
                    Fill = new SolidColorBrush(Colors.DarkSlateGray),
                    Margin = new Thickness(2)
                };
            }

            ship.Orientation = orientation;
            ship.Positions.AddRange(positions);
            _placedShips.Add(ship);

            if (_remainingShips[shipType] > 0)
            {
                _remainingShips[shipType]--;
                CheckSetupCompletion();
            }
            return true;
        }

        private Ship CreateShip(ShipTypes type)
        {
            return type switch
            {
                ShipTypes.Battleship => new Battleship(),
                ShipTypes.Cruiser => new Cruiser(),
                ShipTypes.Destroyer => new Destroyer(),
                ShipTypes.Boat => new Boat(),
                _ => throw new ArgumentException("Invalid ship type")
            };
        }

        private bool IsPositionValid(int x, int y)
        {
            if (x < 0 || x >= GridSize || y < 0 || y >= GridSize)
                return false;

            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = x + dx;
                    int ny = y + dy;

                    if (nx >= 0 && nx < GridSize && ny >= 0 && ny < GridSize)
                    {
                        var cell = MyGrid.Children[ny * GridSize + nx] as Border;
                        if ((CellState)cell.Tag == CellState.Ship)
                            return false;
                    }
                }
            }
            return true;
        }

        private void UpdateCell(UniformGrid grid, int x, int y, CellState state)
        {
            var cell = grid.Children[y * GridSize + x] as Border;
            cell.Background = GetCellBrush(state);
            cell.Tag = state;
        }

        private void CheckSetupCompletion()
        {
            bool allPlaced = _remainingShips.All(kv => kv.Value == 0);

            readyButton.IsEnabled = allPlaced;

            if (readyButton.IsEnabled)
            {
                readyButton.Background = new SolidColorBrush(Color.FromRgb(0, 149, 255));
            }
        }

        private void HighlightPotentialPosition(int col, int row, int size, Orientation orientation)
        {
            ClearHighlights();

            bool isValid = true;
            for (int i = 0; i < size; i++)
            {
                int x = orientation == Orientation.Horizontal ? col + i : col;
                int y = orientation == Orientation.Vertical ? row + i : row;

                if (!IsPositionValid(x, y)) isValid = false;
            }

            for (int i = 0; i < size; i++)
            {
                int x = orientation == Orientation.Horizontal ? col + i : col;
                int y = orientation == Orientation.Vertical ? row + i : row;

                if (IsPositionValid(x, y))
                {
                    var cell = MyGrid.Children[y * GridSize + x] as Border;
                    cell.Background = new SolidColorBrush(isValid ?
                        Colors.LightGreen : Colors.LightPink);
                }
            }
        }

        private void ClearHighlights()
        {
            foreach (Border cell in MyGrid.Children)
            {
                if (cell.Tag is CellState state && state == CellState.Empty)
                {
                    cell.Background = new SolidColorBrush(Colors.Transparent);
                    cell.Child = null;
                }
            }
        }

        private void MakeRandomShot()
        {
            if (!_myTurn) return;

            var availableCells = new List<Point>();
            for (int y = 0; y < GridSize; y++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    var cell = EnemyGrid.Children[y * GridSize + x] as Border;
                    if ((CellState)cell.Tag == CellState.Empty)
                    {
                        availableCells.Add(new Point(x, y));
                    }
                }
            }

            if (availableCells.Count > 0)
            {
                var random = new Random();
                var target = availableCells[random.Next(availableCells.Count)];
                _client.SendMessageAsync($"SHOT|{target.X}|{target.Y}").Wait();
            }

            _myTurn = false;
            EnemyGrid.IsHitTestVisible = false;
            statusBox.Text = "Enemy's turn";
            ChatBox.IsEnabled = true;
        }

        private void HighlightShipArea(int x, int y)
        {
            ClearHighlights();

            var shipType = GetSelectedShipType();
            if (shipType == null) return;

            var ship = CreateShip(shipType.Value);
            bool isValid = true;

            for (int i = 0; i < ship.Size; i++)
            {
                int cx = shipOrientation == Orientation.Horizontal ? x + i : x;
                int cy = shipOrientation == Orientation.Vertical ? y + i : y;

                if (!IsPositionValid(cx, cy))
                {
                    isValid = false;
                    break;
                }
            }

            for (int i = 0; i < ship.Size; i++)
            {
                int cx = shipOrientation == Orientation.Horizontal ? x + i : x;
                int cy = shipOrientation == Orientation.Vertical ? y + i : y;

                if (cx < 0 || cx >= GridSize || cy < 0 || cy >= GridSize) continue;

                var cell = MyGrid.Children[cy * GridSize + cx] as Border;
                cell.Background = new SolidColorBrush(isValid ?
                    Color.FromArgb(100, 0, 255, 0) :
                    Color.FromArgb(100, 255, 0, 0));
            }
        }

        private Brush GetCellBrush(CellState state)
        {
            return state switch
            {
                CellState.Ship => new SolidColorBrush(Colors.DarkSlateGray),
                CellState.Hit => new SolidColorBrush(Colors.Red),
                CellState.Miss => new SolidColorBrush(Colors.White),
                CellState.Destroyed => new SolidColorBrush(Colors.Red),
                _ => new SolidColorBrush(Colors.Transparent)
            };
        }

        private ShipTypes? GetSelectedShipType()
        {
            var selected = ShipPanel.Children.OfType<Border>()
                .LastOrDefault(b => b.IsMouseOver);

            return selected?.Tag as ShipTypes?;
        }

        private Point GetCellPosition(Border cell, UniformGrid grid)
        {
            int index = grid.Children.IndexOf(cell);
            return new Point(index % GridSize, index / GridSize);
        }

        private void ShowEnemyReadyNotification()
        {
            Dispatcher.Invoke(() =>
            {
                var notification = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(200, 30, 30, 30)),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(15, 15, 15, 15),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, -100, 0, 0),
                    Opacity = 0,
                    RenderTransform = new TranslateTransform(1450, 0),
                    Child = new TextBlock
                    {
                        Text = "THE ENEMY IS READY!",
                        Foreground = Brushes.White,
                        FontSize = 18,
                        FontWeight = FontWeights.Bold
                    }
                };

                MainGrid.Children.Add(notification);

                var showAnimation = new Storyboard();

                var translateAnimation = new DoubleAnimation
                {
                    From = -100,
                    To = 110,
                    Duration = TimeSpan.FromSeconds(0.8),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                Storyboard.SetTargetProperty(translateAnimation, new PropertyPath("RenderTransform.Y"));

                var opacityAnimation = new DoubleAnimation
                {
                    From = 0,
                    To = 1,
                    Duration = TimeSpan.FromSeconds(0.5)
                };
                Storyboard.SetTargetProperty(opacityAnimation, new PropertyPath(OpacityProperty));

                showAnimation.Children.Add(translateAnimation);
                showAnimation.Children.Add(opacityAnimation);

                var hideAnimation = new Storyboard();

                var translateBackAnimation = new DoubleAnimation
                {
                    To = -100,
                    Duration = TimeSpan.FromSeconds(0.8),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                };
                Storyboard.SetTargetProperty(translateBackAnimation, new PropertyPath("RenderTransform.Y"));

                var opacityBackAnimation = new DoubleAnimation
                {
                    To = 0,
                    Duration = TimeSpan.FromSeconds(0.5)
                };
                Storyboard.SetTargetProperty(opacityBackAnimation, new PropertyPath(OpacityProperty));

                hideAnimation.Children.Add(translateBackAnimation);
                hideAnimation.Children.Add(opacityBackAnimation);

                showAnimation.Begin(notification, true);

                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
                timer.Tick += (s, e) =>
                {
                    timer.Stop();
                    hideAnimation.Completed += (ss, ee) =>
                    {
                        MainGrid.Children.Remove(notification);
                    };
                    hideAnimation.Begin(notification, true);
                };
                timer.Start();
            });
        }

        private void ShowCountdown()
        {
            Dispatcher.Invoke(() =>
            {
                OverlayCanvas.Children.Clear();

                var container = new Grid
                {
                    Width = ActualWidth,
                    Height = ActualHeight,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch
                };

                var countText = new TextBlock
                {
                    FontSize = 200,
                    Foreground = new SolidColorBrush(Colors.SteelBlue),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    RenderTransform = new ScaleTransform(),
                    Opacity = 0
                };

                countText.Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 20,
                    ShadowDepth = 0,
                    Opacity = 0.7
                };

                container.Children.Add(countText);
                OverlayCanvas.Children.Add(container);

                Canvas.SetLeft(container, (OverlayCanvas.ActualWidth - container.Width) / 2);
                Canvas.SetTop(container, (OverlayCanvas.ActualHeight - container.Height) / 2);

                int currentCount = 5;
                countText.Text = currentCount.ToString();

                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };

                timer.Tick += (s, e) =>
                {
                    currentCount--;
                    if (currentCount > 0)
                    {
                        countText.Text = currentCount.ToString();
                        AnimateCountText(countText);
                    }
                    else
                    {
                        countText.Text = "GO TO FIGHT!";
                        AnimateCountText(countText);
                        timer.Stop();

                        var hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                        hideTimer.Tick += (ss, ee) =>
                        {
                            OverlayCanvas.Children.Clear();
                            hideTimer.Stop();
                        };
                        hideTimer.Start();
                    }
                };

                AnimateCountText(countText);
                timer.Start();
            });
        }

        private void AnimateCountText(TextBlock text)
        {
            var animation = new Storyboard();

            var opacityAnim = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromSeconds(1),
                AutoReverse = true
            };

            var scaleAnim = new DoubleAnimation
            {
                From = 0.3,
                To = 1.3,
                Duration = TimeSpan.FromSeconds(1),
                EasingFunction = new ElasticEase { Oscillations = 1 }
            };

            Storyboard.SetTargetProperty(opacityAnim, new PropertyPath(OpacityProperty));
            Storyboard.SetTargetProperty(scaleAnim, new PropertyPath("RenderTransform.ScaleX"));
            Storyboard.SetTargetProperty(scaleAnim, new PropertyPath("RenderTransform.ScaleY"));

            animation.Children.Add(opacityAnim);
            animation.Children.Add(scaleAnim);
            animation.Begin(text);
        }

        private async void SendMessage()
        {
            string text = ChatBox.Text;
            if (!string.IsNullOrWhiteSpace(text))
            {
                await _client.SendMessageAsync($"CHAT|{_username}|{text}");
                ChatBox.Clear();
            }
        }

        private void OnMessageReceived(string message)
        {
            Dispatcher.Invoke(() =>
            {
                if (message.StartsWith("OPPONENT|"))
                {
                    _opponentName = message.Split('|')[1];
                    OpponentName.Text = _opponentName;
                    OpponentName.Foreground = Brushes.Red;
                }
                else if (message.StartsWith("OPPONENT_LEFT|"))
                {
                    var opponentName = message.Split('|')[1];
                    Dispatcher.Invoke(() =>
                    {
                        OpponentName.Text = $"{opponentName} (disconnected)";
                        EnemyGrid.IsHitTestVisible = false;
                    });
                }
                else if (message == "START")
                {
                    _gameStarted = true;
                    statusBox.Text = _myTurn ? "Your turn!" : "Enemy's turn";
                }
                else if (message == "START_COUNTDOWN")
                {
                    ShowCountdown();
                }
                else if (message.StartsWith("CHAT|"))
                {
                    var parts = message.Split('|');
                    if (parts.Length >= 3)
                    {
                        ChatList.Items.Add($"[{parts[1]}]: {parts[2]}");
                    }
                }
                else if (message.StartsWith("PLAYER_READY|"))
                {
                    var count = int.Parse(message.Split('|')[1]);
                    readinessStatus.Text = $"Ready: {count}/2";
                    var isOpponentReady = count >= 1 && !_isSetupComplete;

                    if (count == 1 && !_isSetupComplete)
                    {
                        statusBox.Text = "The enemy is ready!";
                        ShowEnemyReadyNotification();
                    }
                }
                else if (message == "YOUR_TURN")
                {
                    _myTurn = true;
                    statusBox.Text = "Your turn!";
                    EnemyGrid.IsHitTestVisible = true;
                    StartTurnTimer();
                }
                else if (message.StartsWith("ATTACK_RESULT|"))
                {
                    var parts = message.Split('|');
                    int x = int.Parse(parts[1]);
                    int y = int.Parse(parts[2]);
                    string result = parts[3];

                    var cell = EnemyGrid.Children[y * GridSize + x] as Border;
                    cell.Background = result switch
                    {
                        "HIT" => Brushes.Red,
                        "DESTROYED" => Brushes.Red,
                        "MISS" => Brushes.White,
                        _ => Brushes.Transparent
                    };

                    _myTurn = result != "MISS";
                    EnemyGrid.IsHitTestVisible = _myTurn;
                    statusBox.Text = _myTurn ? "Your turn!" : "Enemy's turn";
                }
                else if (message.StartsWith("DEFENSE_HIT|"))
                {
                    var parts = message.Split('|');
                    int x = int.Parse(parts[1]);
                    int y = int.Parse(parts[2]);
                    var result = parts[3];

                    var cell = MyGrid.Children[y * GridSize + x] as Border;
                    cell.Background = result switch
                    {
                        "HIT" => Brushes.Red,
                        "DESTROYED" => Brushes.Red,
                        _ => Brushes.Transparent
                    };
                }
                else if (message.StartsWith("DEFENSE_MISS|"))
                {
                    var parts = message.Split('|');
                    int x = int.Parse(parts[1]);
                    int y = int.Parse(parts[2]);

                    var cell = MyGrid.Children[y * GridSize + x] as Border;
                    cell.Background = Brushes.White;
                    cell.Tag = CellState.Miss;
                }
                else if (message.StartsWith("AUTO_MISS|"))
                {
                    var parts = message.Split('|');
                    int x = int.Parse(parts[1]);
                    int y = int.Parse(parts[2]);

                    var grid = _myTurn ? EnemyGrid : MyGrid;
                    var cell = grid.Children[y * GridSize + x] as Border;
                    cell.Background = Brushes.White;
                    cell.Tag = CellState.Miss;
                }
                else if (message.StartsWith("ENEMY_SHIP_DESTROYED|"))
                {
                    MarkDestroyedShipArea(message, EnemyGrid);
                }
                else if (message.StartsWith("MY_SHIP_DESTROYED|"))
                {
                    MarkDestroyedShipArea(message, MyGrid);
                }

                else if (message.StartsWith("GAME_OVER|"))
                {
                    var parts = message.Split('|');
                    var result = parts[1];
                    var ratingChange = int.Parse(parts[2]);

                    statusBox.Text = result == "WIN"
                        ? $"You won!"
                        : $"You lost!";

                    EnemyGrid.IsHitTestVisible = false;
                    _myTurn = false;
                    _gameStarted = false;
                    _turnTimer.Stop();

                    Dispatcher.Invoke(() =>
                    {
                        ReturnTimerText.Visibility = Visibility.Visible;
                        _returnTimeRemaining = 30;
                        _returnToMenuTimer.Start();
                    });

                    var mainWindow = Application.Current.Windows.OfType<MainMenuWindow>().FirstOrDefault();
                    mainWindow?.UpdateRating(ratingChange);
                }
            });
        }

        private void MarkDestroyedShipArea(string message, UniformGrid grid)
        {
            var parts = message.Split('|');
            int startX = int.Parse(parts[1]);
            int startY = int.Parse(parts[2]);
            int size = int.Parse(parts[3]);
            Orientation orientation = (Orientation)Enum.Parse(typeof(Orientation), parts[4]);

            HashSet<Point> areaCells = new HashSet<Point>();

            for (int i = 0; i < size; i++)
            {
                int x = orientation == Orientation.Horizontal ? startX + i : startX;
                int y = orientation == Orientation.Vertical ? startY + i : startY;

                if (x >= 0 && x < GridSize && y >= 0 && y < GridSize)
                {
                    int index = y * GridSize + x;
                    var cell = grid.Children[index] as Border;
                    cell.Tag = CellState.Destroyed;
                    cell.Background = GetCellBrush(CellState.Destroyed);
                }
            }

            int minX = startX - 1;
            int maxX = orientation == Orientation.Horizontal ? startX + size : startX + 1;
            int minY = startY - 1;
            int maxY = orientation == Orientation.Vertical ? startY + size : startY + 1;

            if (orientation == Orientation.Horizontal)
            {
                maxX = startX + size;
            }
            else
            {
                maxY = startY + size;
            }

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    if (x < 0 || x >= GridSize || y < 0 || y >= GridSize)
                        continue;

                    int index = y * GridSize + x;
                    if (index < 0 || index >= grid.Children.Count)
                        continue;

                    var cell = grid.Children[index] as Border;

                    areaCells.Add(new Point(x, y));
                }
            }

            foreach (var point in areaCells)
            {
                int index = (int)point.Y * GridSize + (int)point.X;
                if (index < 0 || index >= grid.Children.Count) continue;

                var cell = grid.Children[index] as Border;
                if (cell == null) continue;

                if ((CellState)cell.Tag == CellState.Empty)
                {
                    cell.Background = Brushes.White;
                    cell.Tag = CellState.Miss;
                }
            }
        }

        private void ShipControl_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_isSetupComplete) return;

            var shipType = (ShipTypes)((FrameworkElement)sender).Tag;
            if (_remainingShips[shipType] <= 0) return;

            var data = new DataObject();
            data.SetData("ShipType", shipType);
            data.SetData("Orientation", shipOrientation);
            DragDrop.DoDragDrop((UIElement)sender, data, DragDropEffects.Move);
        }

        private void MyGrid_DragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent("ShipType")) return;

            var shipType = (ShipTypes)e.Data.GetData("ShipType");
            var orientation = (Orientation)e.Data.GetData("Orientation");
            var ship = CreateShip(shipType);
            var pos = e.GetPosition(MyGrid);

            double cellWidth = MyGrid.ActualWidth / GridSize;
            double cellHeight = MyGrid.ActualHeight / GridSize;

            int col = (int)(pos.X / cellWidth);
            int row = (int)(pos.Y / cellHeight);

            HighlightPotentialPosition(col, row, ship.Size, orientation);
        }

        private void MyGrid_Drop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent("ShipType")) return;

            var shipType = (ShipTypes)e.Data.GetData("ShipType");
            var orientation = (Orientation)e.Data.GetData("Orientation");
            var pos = e.GetPosition(MyGrid);

            double cellWidth = MyGrid.ActualWidth / GridSize;
            double cellHeight = MyGrid.ActualHeight / GridSize;

            int col = (int)(pos.X / cellWidth);
            int row = (int)(pos.Y / cellHeight);

            if (PlaceShip(col, row, shipType, orientation))
            {
                UpdateShipPanel(shipType);
            }
        }

        private void MyGrid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_isSetupComplete) return;

            var cell = e.Source as Border;
            if (cell == null) return;

            var pos = GetCellPosition(cell, MyGrid);
            var shipType = GetSelectedShipType();

            if (shipType.HasValue && PlaceShip((int)pos.X, (int)pos.Y, shipType.Value, shipOrientation))
            {
                CheckSetupCompletion();
            }
        }

        private void Rotate_Click(object sender, RoutedEventArgs e)
        {
            shipOrientation = shipOrientation == Orientation.Horizontal
                ? Orientation.Vertical
                : Orientation.Horizontal;
        }

        private void ReadyButton_Click(object sender, RoutedEventArgs e)
        {
            var sb = new StringBuilder("READY|");
            foreach (var ship in _placedShips)
            {
                var startCell = ship.Positions[0];
                sb.Append($"{ship.Type},{ship.Orientation},{startCell.X},{startCell.Y},{ship.Size};");
            }
            _client.SendMessageAsync(sb.ToString().TrimEnd(';')).Wait();
            _isSetupComplete = true;
            readyButton.IsEnabled = false;
            ShipPanel.IsEnabled = false;
        }

        private void Send_Click(object sender, RoutedEventArgs e) => SendMessage();

        private void ChatBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) SendMessage();
        }

        private void Grid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            double cellSize = Math.Min(MyGrid.ActualWidth / GridSize, MyGrid.ActualHeight / GridSize);

            foreach (Border cell in MyGrid.Children.OfType<Border>())
            {
                cell.Width = cellSize;
                cell.Height = cellSize;
            }

            foreach (Border cell in EnemyGrid.Children.OfType<Border>())
            {
                cell.Width = cellSize;
                cell.Height = cellSize;
            }

            if (OverlayCanvas.Children.Count > 0)
            {
                var container = OverlayCanvas.Children[0] as Grid;
                if (container != null)
                {
                    container.Width = ActualWidth;
                    container.Height = ActualHeight;
                    Canvas.SetLeft(container, (OverlayCanvas.ActualWidth - container.Width) / 2);
                    Canvas.SetTop(container, (OverlayCanvas.ActualHeight - container.Height) / 2);
                }
            }
        }

        private void MyCell_MouseEnter(object sender, MouseEventArgs e)
        {
            if (_isSetupComplete) return;

            var cell = (Border)sender;
            var point = GetCellPosition(cell, MyGrid);

            int x = Convert.ToInt32(point.X);
            int y = Convert.ToInt32(point.Y);

            HighlightShipArea(x, y);
        }

        private void MyCell_MouseLeave(object sender, MouseEventArgs e)
        {
            ClearHighlights();
        }

        private void EnemyCell_MouseEnter(object sender, MouseEventArgs e)
        {
            var cell = (Border)sender;
            if ((CellState)cell.Tag != CellState.Empty)
            {
                cell.Cursor = Cursors.No;
            }
            else
            {
                cell.Cursor = Cursors.Arrow;
            }
        }

        private void EnemyCell_MouseLeave(object sender, MouseEventArgs e)
        {
            var cell = (Border)sender;
            cell.Cursor = Cursors.Arrow;
        }

        private async void EnemyCell_Click(object sender, MouseButtonEventArgs e)
        {
            if (!_myTurn) return;

            var cell = (Border)sender;
            var state = (CellState)cell.Tag;

            if (state != CellState.Empty)
            {
                return;
            }

            int index = EnemyGrid.Children.IndexOf(cell);
            int x = index % GridSize;
            int y = index / GridSize;

            StopTurnTimer();
            await _client.SendMessageAsync($"SHOT|{x}|{y}");

            cell.Tag = CellState.Miss;
            cell.Background = Brushes.White;
            EnemyGrid.IsHitTestVisible = false;
        }

        private void TurnTimer_Tick(object sender, EventArgs e)
        {
            _timeRemaining--;
            TimerProgress.Value = _timeRemaining;

            if (_timeRemaining <= 0)
            {
                StopTurnTimer();
                MakeRandomShot();
            }
        }

        private void ReturnToMenuTimer_Tick(object sender, EventArgs e)
        {
            _returnTimeRemaining--;
            Dispatcher.Invoke(() =>
            {
                ReturnTimerText.Text = $"Returning in {_returnTimeRemaining}s";
            });

            if (_returnTimeRemaining <= 0)
            {
                _returnToMenuTimer.Stop();
                _isClosingFromButton = true;
                HandleExitRequest();
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!_isClosingFromButton)
            {
                _client.SendMessageAsync("PLAYER_LEFT");
                Application.Current.Shutdown();
            }
            else
            {
                _isClosingFromButton = false;
            }

            _returnToMenuTimer.Stop();
            _turnTimer.Stop();
            _client.MessageReceived -= OnMessageReceived;
            base.OnClosing(e);
        }


        private void ExitButton_Click(object sender, RoutedEventArgs e)
        {
            _isClosingFromButton = true;
            HandleExitRequest();
        }

        private async void HandleExitRequest()
        {
            if (_gameStarted)
            {
                var result = MessageBoxWindow.Show(
                    "You will lose your rating when you exit. Continue?",
                    "Confirmation",
                    MessageBoxButton.YesNo,
                    MessageIcon.Warning,
                    this
                );

                if (result != MessageBoxResult.OK)
                {
                    return;
                }
            }

            if (_client != null)
            {
                await _client.SendMessageAsync("PLAYER_LEFT");
            }

            this.Close();
        }
    }
}