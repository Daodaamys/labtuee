using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TaxiSystemLab2
{
    // ========== Перечисления ==========
    public enum CarCategory { Economy, Comfort, Business }
    public enum OrderStatus { Created, Assigned, InProgress, Completed, Cancelled }
    public enum TariffType { Econom, Comfort, Business }

    // ========== Struct Location (record) ==========
    public record Location(double Latitude, double Longitude)
    {
        public double DistanceTo(Location other)
        {
            double dx = Latitude - other.Latitude;
            double dy = Longitude - other.Longitude;
            return Math.Sqrt(dx * dx + dy * dy) * 111.0;
        }

        public override string ToString() => $"{Latitude:F4},{Longitude:F4}";
    }

    // ========== Абстрактный класс Person ==========
    public abstract class Person
    {
        public string Name { get; set; }
        public string Phone { get; set; }
        public double Rating { get; set; }

        protected Person(string name, string phone)
        {
            Name = name;
            Phone = phone;
            Rating = 5.0;
        }

        public abstract string GetInfo();
    }

    // ========== Класс Passenger ==========
    public class Passenger : Person
    {
        public List<TaxiOrder> OrderHistory { get; } = new();

        public Passenger(string name, string phone) : base(name, phone) { }

        public override string GetInfo() => $"Пассажир: {Name}, рейтинг: {Rating:F1}";
    }

    // ========== Класс Driver ==========
    public class Driver : Person
    {
        public Car Car { get; set; }
        public bool IsAvailable { get; set; } = true;
        public Location CurrentLocation { get; set; }
        public List<TaxiOrder> CompletedOrders { get; } = new();

        public Driver(string name, string phone, Car car, Location location) : base(name, phone)
        {
            Car = car;
            CurrentLocation = location;
        }

        public override string GetInfo() => $"Водитель: {Name}, авто: {Car}, рейтинг: {Rating:F1}";
    }

    // ========== Класс Car ==========
    public class Car
    {
        public string Brand { get; set; }
        public string Model { get; set; }
        public CarCategory Category { get; set; }
        public string LicensePlate { get; set; }

        public Car(string brand, string model, CarCategory category, string licensePlate)
        {
            Brand = brand;
            Model = model;
            Category = category;
            LicensePlate = licensePlate;
        }

        public override string ToString() => $"{Brand} {Model} ({Category})";
    }

    // ========== Основной класс для коллекции: TaxiOrder ==========
    public class TaxiOrder
    {
        private static int _nextId = 1;

        // автоматически генерируемое поле
        public int Id { get; private set; }

        // автоматически генерируемое поле
        public DateTime CreatedAt { get; private set; }

        // строковые поля
        public string Comment { get; set; }         // может быть null
        public string PromoCode { get; set; }       // может быть null

        // числовые поля с ограничениями
        private double _price;
        public double Price
        {
            get => _price;
            set
            {
                if (value <= 0) throw new ArgumentException("Price must be > 0");
                _price = value;
            }
        }

        private double _distance;
        public double Distance
        {
            get => _distance;
            set
            {
                if (value <= 0) throw new ArgumentException("Distance must be > 0");
                _distance = value;
            }
        }

        private int _durationMinutes;
        public int DurationMinutes
        {
            get => _durationMinutes;
            set
            {
                if (value <= 0) throw new ArgumentException("Duration must be > 0");
                _durationMinutes = value;
            }
        }

        // enum поля
        public TariffType Tariff { get; set; }
        public OrderStatus Status { get; set; }

        // struct поля
        public Location Pickup { get; set; }
        public Location Destination { get; set; }

        // поля других классов
        public Passenger Passenger { get; set; }   // обязательное
        public Driver? Driver { get; set; }         // может быть null

        public TaxiOrder()
        {
            Id = _nextId++;
            CreatedAt = DateTime.Now;
            Status = OrderStatus.Created;
        }

        public TaxiOrder(Passenger passenger, Location from, Location to, TariffType tariff,
                         double price, double distance, int duration,
                         string comment = null, string promo = null) : this()
        {
            Passenger = passenger ?? throw new ArgumentNullException(nameof(passenger));
            Pickup = from;
            Destination = to;
            Tariff = tariff;
            Price = price;
            Distance = distance;
            DurationMinutes = duration;
            Comment = comment;
            PromoCode = promo;
        }

        public override string ToString()
        {
            return $"#{Id} [{Status}] {Passenger.Name} -> {Tariff}, цена: {Price}, комментарий: {Comment ?? "—"}";
        }

        // Метод для сериализации в CSV (одна строка)
        public string ToCsv()
        {
            // Экранирование запятых в строковых полях
            string Escape(string s) => s?.Contains(',') == true ? $"\"{s}\"" : s ?? "";

            return $"{Id},{CreatedAt:O},{Escape(Comment)},{Escape(PromoCode)}," +
                   $"{Price},{Distance},{DurationMinutes}," +
                   $"{Tariff},{Status}," +
                   $"{Pickup.Latitude},{Pickup.Longitude}," +
                   $"{Destination.Latitude},{Destination.Longitude}," +
                   $"{Passenger.Name},{Passenger.Phone}"; // упрощённо: сохраняем только имя и телефон пассажира
        }

        // Статический метод для создания из CSV (парсинг строки)
        public static TaxiOrder FromCsv(string line, List<Passenger> passengers)
        {
            var parts = ParseCsvLine(line);
            if (parts.Length < 15) throw new FormatException("Недостаточно полей в CSV");

            int id = int.Parse(parts[0]);
            DateTime createdAt = DateTime.Parse(parts[1]);
            string comment = parts[2] == "" ? null : parts[2];
            string promo = parts[3] == "" ? null : parts[3];
            double price = double.Parse(parts[4]);
            double distance = double.Parse(parts[5]);
            int duration = int.Parse(parts[6]);
            TariffType tariff = Enum.Parse<TariffType>(parts[7]);
            OrderStatus status = Enum.Parse<OrderStatus>(parts[8]);
            double latFrom = double.Parse(parts[9]);
            double lonFrom = double.Parse(parts[10]);
            double latTo = double.Parse(parts[11]);
            double lonTo = double.Parse(parts[12]);
            string passName = parts[13];
            string passPhone = parts[14];

            // Ищем существующего пассажира или создаём нового
            var passenger = passengers.FirstOrDefault(p => p.Name == passName && p.Phone == passPhone);
            if (passenger == null)
            {
                passenger = new Passenger(passName, passPhone);
                passengers.Add(passenger);
            }

            var order = new TaxiOrder
            {
                Id = id,
                CreatedAt = createdAt,
                Comment = comment,
                PromoCode = promo,
                Price = price,
                Distance = distance,
                DurationMinutes = duration,
                Tariff = tariff,
                Status = status,
                Pickup = new Location(latFrom, lonFrom),
                Destination = new Location(latTo, lonTo),
                Passenger = passenger
            };
            // Восстанавливаем счётчик id, чтобы не было конфликтов
            if (id >= _nextId) _nextId = id + 1;
            return order;
        }

        // Вспомогательный метод для разбора CSV с учётом кавычек
        private static string[] ParseCsvLine(string line)
        {
            var result = new List<string>();
            var current = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"' && (i == 0 || line[i - 1] != '\\'))
                {
                    inQuotes = !inQuotes;
                }
                else if (c == ',' && !inQuotes)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
            result.Add(current.ToString());
            return result.ToArray();
        }
    }

    // ========== Исключения ==========
    public class NoAvailableDriversException : Exception
    {
        public NoAvailableDriversException(string message) : base(message) { }
        public override string Message => $"Нет свободных водителей: {base.Message}";
    }

    // ========== Интерфейс сервиса такси (не обязателен для ЛР2, но оставим) ==========
    public interface ITaxiService { /* ... */ }

    // ========== Основная программа ==========
    class Program
    {
        private static List<TaxiOrder> orders = new List<TaxiOrder>();
        private static List<Passenger> passengers = new List<Passenger>(); // для хранения пассажиров
        private static List<Driver> drivers = new List<Driver>(); // для возможного использования
        private static string currentFileName;
        private static DateTime initTime = DateTime.Now;

        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("=== Управление коллекцией заказов такси ===\n");

            // Получение имени файла из аргументов командной строки или ввод пользователя
            if (args.Length > 0)
            {
                currentFileName = args[0];
            }
            else
            {
                Console.Write("Введите имя файла для загрузки данных (например, orders.csv): ");
                currentFileName = Console.ReadLine();
            }

            // Загрузка данных из файла, если он существует
            LoadFromFile(currentFileName);

            // Главный цикл команд
            bool running = true;
            while (running)
            {
                Console.Write("\n> ");
                string input = Console.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(input)) continue;

                string command = input.Split(' ')[0].ToLower();
                string argsLine = input.Length > command.Length ? input.Substring(command.Length).Trim() : "";

                try
                {
                    switch (command)
                    {
                        case "help": ShowHelp(); break;
                        case "info": ShowInfo(); break;
                        case "show": ShowAll(); break;
                        case "insert": InsertOrder(); break;
                        case "update": UpdateOrder(argsLine); break;
                        case "remove_key": RemoveOrder(argsLine); break;
                        case "clear": ClearAll(); break;
                        case "save": SaveToFile(); break;
                        case "execute_script": ExecuteScript(argsLine); break;
                        case "print_ascending": PrintAscending(); break;
                        case "print_descending": PrintDescending(); break;
                        case "sum_price": SumField("Price"); break;
                        case "sum_distance": SumField("Distance"); break;
                        case "average_price": AverageField("Price"); break;
                        case "average_distance": AverageField("Distance"); break;
                        case "exit": running = false; break;
                        default: Console.WriteLine("Неизвестная команда. Введите help для справки."); break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Ошибка: {ex.Message}");
                }
            }
        }

        // ---------- Команды ----------
        static void ShowHelp()
        {
            Console.WriteLine("\nДоступные команды:");
            Console.WriteLine("  help                        - показать справку");
            Console.WriteLine("  info                        - информация о коллекции");
            Console.WriteLine("  show                        - вывести все элементы");
            Console.WriteLine("  insert                      - добавить новый заказ (пошаговый ввод)");
            Console.WriteLine("  update <id>                 - обновить заказ по ID");
            Console.WriteLine("  remove_key <id>             - удалить заказ по ID");
            Console.WriteLine("  clear                       - очистить коллекцию");
            Console.WriteLine("  save                        - сохранить в файл");
            Console.WriteLine("  execute_script <file>       - выполнить команды из файла");
            Console.WriteLine("  print_ascending             - вывести заказы по возрастанию ID");
            Console.WriteLine("  print_descending            - вывести заказы по убыванию ID");
            Console.WriteLine("  sum_price / sum_distance    - сумма указанного поля");
            Console.WriteLine("  average_price / average_distance - среднее значение поля");
            Console.WriteLine("  exit                        - выход");
        }

        static void ShowInfo()
        {
            Console.WriteLine($"Тип коллекции: List<TaxiOrder>");
            Console.WriteLine($"Дата инициализации: {initTime}");
            Console.WriteLine($"Количество элементов: {orders.Count}");
        }

        static void ShowAll()
        {
            if (!orders.Any())
            {
                Console.WriteLine("Коллекция пуста.");
                return;
            }
            foreach (var order in orders)
                Console.WriteLine(order);
        }

        static void InsertOrder()
        {
            try
            {
                Console.WriteLine("Введите данные нового заказа:");

                // Пассажир
                Console.Write("Имя пассажира: ");
                string passName = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(passName)) throw new Exception("Имя не может быть пустым");
                Console.Write("Телефон пассажира: ");
                string passPhone = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(passPhone)) throw new Exception("Телефон не может быть пустым");

                var passenger = passengers.FirstOrDefault(p => p.Name == passName && p.Phone == passPhone);
                if (passenger == null)
                {
                    passenger = new Passenger(passName, passPhone);
                    passengers.Add(passenger);
                }

                // Координаты
                Location pickup = ReadLocation("подачи");
                Location dest = ReadLocation("назначения");

                // Тариф
                Console.WriteLine("Доступные тарифы: " + string.Join(", ", Enum.GetNames<TariffType>()));
                Console.Write("Тариф: ");
                if (!Enum.TryParse<TariffType>(Console.ReadLine(), true, out var tariff))
                    throw new Exception("Некорректный тариф");

                // Числовые поля
                double price = ReadDouble("Цена", v => v > 0);
                double distance = ReadDouble("Расстояние", v => v > 0);
                int duration = ReadInt("Длительность (минут)", v => v > 0);

                // Опциональные строки
                Console.Write("Комментарий (Enter для пропуска): ");
                string comment = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(comment)) comment = null;

                Console.Write("Промокод (Enter для пропуска): ");
                string promo = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(promo)) promo = null;

                var order = new TaxiOrder(passenger, pickup, dest, tariff, price, distance, duration, comment, promo);
                orders.Add(order);
                Console.WriteLine($"Заказ #{order.Id} добавлен.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка ввода: {ex.Message}. Попробуйте снова.");
            }
        }

        static void UpdateOrder(string arg)
        {
            if (!int.TryParse(arg, out int id))
            {
                Console.WriteLine("Укажите корректный ID: update <id>");
                return;
            }

            var order = orders.FirstOrDefault(o => o.Id == id);
            if (order == null)
            {
                Console.WriteLine($"Заказ с ID {id} не найден.");
                return;
            }

            Console.WriteLine($"Редактирование заказа #{id}. Оставьте поле пустым, чтобы оставить текущее значение.");

            // Обновление полей (аналогично insert, но с проверкой на пустой ввод)
            try
            {
                // Пассажир
                Console.Write($"Имя пассажира (текущее: {order.Passenger.Name}): ");
                string passName = Console.ReadLine();
                if (!string.IsNullOrWhiteSpace(passName))
                {
                    Console.Write($"Телефон пассажира (текущее: {order.Passenger.Phone}): ");
                    string passPhone = Console.ReadLine();
                    if (string.IsNullOrWhiteSpace(passPhone)) throw new Exception("Телефон не может быть пустым при изменении имени");
                    var passenger = passengers.FirstOrDefault(p => p.Name == passName && p.Phone == passPhone);
                    if (passenger == null)
                    {
                        passenger = new Passenger(passName, passPhone);
                        passengers.Add(passenger);
                    }
                    order.Passenger = passenger;
                }

                // Координаты (можно оставить старые)
                Console.Write("Изменить координаты? (y/n): ");
                if (Console.ReadLine()?.ToLower() == "y")
                {
                    order.Pickup = ReadLocation("подачи");
                    order.Destination = ReadLocation("назначения");
                }

                // Тариф
                Console.Write($"Тариф (текущий: {order.Tariff}): ");
                string tariffStr = Console.ReadLine();
                if (!string.IsNullOrWhiteSpace(tariffStr) && Enum.TryParse<TariffType>(tariffStr, true, out var tariff))
                    order.Tariff = tariff;

                // Числовые поля
                UpdateDoubleField("Цена", order, o => o.Price, (o, v) => o.Price = v);
                UpdateDoubleField("Расстояние", order, o => o.Distance, (o, v) => o.Distance = v);
                UpdateIntField("Длительность", order, o => o.DurationMinutes, (o, v) => o.DurationMinutes = v);

                // Комментарий
                Console.Write($"Комментарий (текущий: {order.Comment ?? "null"}): ");
                string comment = Console.ReadLine();
                if (!string.IsNullOrWhiteSpace(comment))
                    order.Comment = comment;
                else if (comment == "") // пустая строка — установить null
                    order.Comment = null;

                Console.Write($"Промокод (текущий: {order.PromoCode ?? "null"}): ");
                string promo = Console.ReadLine();
                if (!string.IsNullOrWhiteSpace(promo))
                    order.PromoCode = promo;
                else if (promo == "")
                    order.PromoCode = null;

                Console.WriteLine("Заказ обновлён.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка при обновлении: {ex.Message}");
            }
        }

        static void RemoveOrder(string arg)
        {
            if (!int.TryParse(arg, out int id))
            {
                Console.WriteLine("Укажите корректный ID: remove_key <id>");
                return;
            }
            var order = orders.FirstOrDefault(o => o.Id == id);
            if (order == null)
            {
                Console.WriteLine($"Заказ с ID {id} не найден.");
                return;
            }
            orders.Remove(order);
            Console.WriteLine($"Заказ #{id} удалён.");
        }

        static void ClearAll()
        {
            orders.Clear();
            Console.WriteLine("Коллекция очищена.");
        }

        static void SaveToFile()
        {
            try
            {
                using (var writer = new StreamWriter(currentFileName))
                {
                    // Заголовок
                    writer.WriteLine("Id,CreatedAt,Comment,PromoCode,Price,Distance,Duration,Tariff,Status,PickupLat,PickupLon,DestLat,DestLon,PassName,PassPhone");
                    foreach (var order in orders)
                    {
                        writer.WriteLine(order.ToCsv());
                    }
                }
                Console.WriteLine($"Коллекция сохранена в файл {currentFileName}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка сохранения: {ex.Message}");
            }
        }

        static void LoadFromFile(string fileName)
        {
            if (!File.Exists(fileName))
            {
                Console.WriteLine($"Файл {fileName} не найден. Будет создан новый при сохранении.");
                return;
            }

            try
            {
                using (var reader = new StreamReader(fileName))
                {
                    string header = reader.ReadLine(); // пропускаем заголовок
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        var order = TaxiOrder.FromCsv(line, passengers);
                        orders.Add(order);
                    }
                }
                Console.WriteLine($"Загружено {orders.Count} заказов из {fileName}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка загрузки: {ex.Message}. Начинаем с пустой коллекцией.");
            }
        }

        static void ExecuteScript(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                Console.WriteLine("Укажите имя файла скрипта.");
                return;
            }
            if (!File.Exists(fileName))
            {
                Console.WriteLine($"Файл {fileName} не найден.");
                return;
            }

            try
            {
                var lines = File.ReadAllLines(fileName);
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                    Console.WriteLine($"\nВыполняется: {line}");
                    string cmd = line.Split(' ')[0].ToLower();
                    string args = line.Length > cmd.Length ? line.Substring(cmd.Length).Trim() : "";

                    // Простая обработка команд (без вложенного ввода)
                    switch (cmd)
                    {
                        case "insert":
                            // Для упрощения скрипт может содержать поля в одной строке через запятую, но мы не будем усложнять
                            Console.WriteLine("Команда insert в скриптах не поддерживается (требует интерактива)");
                            break;
                        case "update": UpdateOrder(args); break;
                        case "remove_key": RemoveOrder(args); break;
                        case "clear": ClearAll(); break;
                        case "save": SaveToFile(); break;
                        case "print_ascending": PrintAscending(); break;
                        case "print_descending": PrintDescending(); break;
                        case "sum_price": SumField("Price"); break;
                        case "average_price": AverageField("Price"); break;
                        default:
                            Console.WriteLine($"Неизвестная команда в скрипте: {cmd}");
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка выполнения скрипта: {ex.Message}");
            }
        }

        // Дополнительные команды варианта 1
        static void PrintAscending()
        {
            var sorted = orders.OrderBy(o => o.Id);
            foreach (var o in sorted) Console.WriteLine(o);
        }

        static void PrintDescending()
        {
            var sorted = orders.OrderByDescending(o => o.Id);
            foreach (var o in sorted) Console.WriteLine(o);
        }

        static void SumField(string fieldName)
        {
            double sum = fieldName switch
            {
                "Price" => orders.Sum(o => o.Price),
                "Distance" => orders.Sum(o => o.Distance),
                _ => 0
            };
            Console.WriteLine($"Сумма {fieldName}: {sum}");
        }

        static void AverageField(string fieldName)
        {
            if (!orders.Any())
            {
                Console.WriteLine("Коллекция пуста, невозможно вычислить среднее.");
                return;
            }
            double avg = fieldName switch
            {
                "Price" => orders.Average(o => o.Price),
                "Distance" => orders.Average(o => o.Distance),
                _ => 0
            };
            Console.WriteLine($"Среднее {fieldName}: {avg:F2}");
        }

        // ---------- Вспомогательные методы для ввода ----------
        static Location ReadLocation(string name)
        {
            Console.WriteLine($"Введите координаты {name}:");
            double lat = ReadDouble("Широта", v => v >= -90 && v <= 90);
            double lon = ReadDouble("Долгота", v => v >= -180 && v <= 180);
            return new Location(lat, lon);
        }

        static double ReadDouble(string prompt, Func<double, bool> validator = null)
        {
            while (true)
            {
                Console.Write($"{prompt}: ");
                if (double.TryParse(Console.ReadLine(), out double val) && (validator == null || validator(val)))
                    return val;
                Console.WriteLine("Некорректное значение. Попробуйте снова.");
            }
        }

        static int ReadInt(string prompt, Func<int, bool> validator = null)
        {
            while (true)
            {
                Console.Write($"{prompt}: ");
                if (int.TryParse(Console.ReadLine(), out int val) && (validator == null || validator(val)))
                    return val;
                Console.WriteLine("Некорректное значение. Попробуйте снова.");
            }
        }

        static void UpdateDoubleField(string prompt, TaxiOrder order, Func<TaxiOrder, double> getter, Action<TaxiOrder, double> setter)
        {
            Console.Write($"{prompt} (текущее: {getter(order)}): ");
            string input = Console.ReadLine();
            if (!string.IsNullOrWhiteSpace(input) && double.TryParse(input, out double val) && val > 0)
                setter(order, val);
        }

        static void UpdateIntField(string prompt, TaxiOrder order, Func<TaxiOrder, int> getter, Action<TaxiOrder, int> setter)
        {
            Console.Write($"{prompt} (текущее: {getter(order)}): ");
            string input = Console.ReadLine();
            if (!string.IsNullOrWhiteSpace(input) && int.TryParse(input, out int val) && val > 0)
                setter(order, val);
        }
    }
}