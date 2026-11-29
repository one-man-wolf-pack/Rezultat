using AnalyzerLibrary;
using Rezultat;

namespace AnalyzerConsumer;

public static class OrderServiceExtensions
{
    extension(OrderService orders)
    {
        public Result<int, string> Resave(int order) => orders.Save(order);
    }
}

public static class ModernCaller
{
    public static void Run(OrderService orders) => /*RZT0001*/orders.Resave(1);
}

public sealed class Holder
{
    public Result<int, string> Field;

    public Result<int, string> Last { get; set; }

    public Result<int, string>? Pending { get; set; }

    public Task<Result<int, string>>? Running { get; set; }

    public Holder? Next { get; set; }

    public Holder[]? Items { get; set; }

    public Result<int, string> this[int index]
    {
        get => Last;
        set => Last = value;
    }

    public Result<int, string> Produce() => Last;

    public Task<Validation<int, string>> ProduceAsync() => Task.FromResult(Validation<int, string>.Valid(0));
}

public static class ConditionalAssignment
{
    public static void Assign(Holder? holder, OrderService orders)
    {
        holder?.Last = orders.Save(40);
        holder?.Field = orders.Save(41);
        holder?[0] = orders.Save(42);
        holder?.Next?.Last = orders.Save(43);
        holder?.Items?[0].Last = orders.Save(44);
        holder?.Running = orders.SaveAsync(45);
        holder?.Pending ??= orders.Save(46);
        /*RZT0001*/
        holder?.Produce();
        /*RZT0001*/
        holder?.Next?.ProduceAsync();
    }
}
