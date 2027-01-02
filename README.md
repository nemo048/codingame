# Решения CodinGame

Боты для [CodinGame](https://www.codingame.com/). Папки сгруппированы по языку и режиму игры. Все лиги одной игры используют общий каталог, история изменений хранится в Git.

## Bot Programming

| Игра | Язык | Решение и тесты |
| --- | --- | --- |
| [Ghost in the Cell](https://www.codingame.com/multiplayer/bot-programming/ghost-in-the-cell) | C# | [Захват и оборона заводов](csharp/bot-programming/ghost-in-the-cell/) |
| [Mad Pod Racing](https://www.codingame.com/multiplayer/bot-programming/mad-pod-racing) | C++17 | [Планирование траекторий](cpp/bot-programming/mad-pod-racing/) |
| [Ocean of Code](https://www.codingame.com/multiplayer/bot-programming/ocean-of-code) | C# | [Поиск подлодки по радиоперехватам](csharp/bot-programming/ocean-of-code/) |

## Optimization

| Игра | Язык | Решение и тесты |
| --- | --- | --- |
| [Code of the Rings](https://www.codingame.com/multiplayer/optimization/code-of-the-rings) | C# | [Поиск коротких программ с циклами](csharp/optimization/code-of-the-rings/) |
| [Code vs Zombies](https://www.codingame.com/multiplayer/optimization/code-vs-zombies) | C# | [Спасение людей и поиск выгодных серий](csharp/optimization/code-vs-zombies/) |
| [Mars Lander](https://www.codingame.com/multiplayer/optimization/mars-lander) | C# | [Посадка с экономией топлива](csharp/optimization/mars-lander/) |

## Code Golf

| Игра | Язык | Решение и тесты |
| --- | --- | --- |
| [Don't Panic](https://www.codingame.com/codegolf/easy/don%27t-panic) | C# | [Управление клонами за 198 символов](csharp/code-golf/don%27t-panic/) |
| [Power of Thor](https://www.codingame.com/codegolf/easy/power-of-thor) | C# | [Кратчайший путь к цели (201)](csharp/code-golf/power-of-thor/) |
| [Temperatures](https://www.codingame.com/codegolf/easy/temperature-code-golf) | C# | [Ближайшая температура (127)](csharp/code-golf/temperature-code-golf/) |
| [The Descent](https://www.codingame.com/codegolf/easy/the-descent-codesize) | C# | [Выбор самой высокой горы (107)](csharp/code-golf/the-descent-codesize/) |
| [Unary](https://www.codingame.com/codegolf/easy/chuck-norris-codesize) | C# | [Унарное кодирование (159)](csharp/code-golf/chuck-norris-codesize/) |

## Быстрый старт

Для C# нужен [SDK .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0). Каждый бот имеет отдельный проект NUnit. При первом запуске тестов зависимости загружаются из NuGet.

```sh
git clone https://github.com/nemo048/codingame.git
cd codingame
dotnet test csharp/bot-programming/ghost-in-the-cell/GhostInTheCell.csproj
dotnet test csharp/bot-programming/ocean-of-code/OceanOfCode.csproj
dotnet test csharp/optimization/code-of-the-rings/CodeOfTheRings.csproj
dotnet test csharp/optimization/code-vs-zombies/CodeVsZombies.csproj
dotnet test csharp/optimization/mars-lander/MarsLander.csproj
dotnet test "csharp/code-golf/don't-panic/DontPanic.csproj"
dotnet test csharp/code-golf/chuck-norris-codesize/Unary.csproj
dotnet test csharp/code-golf/power-of-thor/PowerOfThor.csproj
dotnet test csharp/code-golf/temperature-code-golf/Temperatures.csproj
dotnet test csharp/code-golf/the-descent-codesize/TheDescent.csproj
```

Для Mad Pod Racing нужны Bash, g++ и awk. Проверку можно запустить из корня репозитория.

```sh
bash cpp/bot-programming/mad-pod-racing/test.sh
```

## Структура

Путь к игре имеет вид `<язык>/<режим>/<имя-игры>/`. В каждой папке лежат код, проверка и описание алгоритма на русском языке. Общие настройки C# и зависимости NUnit находятся в [csharp/Directory.Build.props](csharp/Directory.Build.props).
