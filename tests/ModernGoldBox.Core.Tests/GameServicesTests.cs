namespace ModernGoldBox.Core.Tests;

public sealed class GameServicesTests
{
    private interface IRule { string Name { get; } }

    private sealed record Rule(string Name) : IRule;

    private sealed class Module(string id, IGameModule? baseModule, Action<GameServices> register) : IGameModule
    {
        public string Id => id;
        public string DisplayName => id;
        public IGameModule? Base => baseModule;
        public void Register(GameServices services) => register(services);
    }

    [Fact]
    public void LaterLayerOverridesEarlierOne()
    {
        var krynn = new Module("krynn", null, s => s.Register<IRule>(new Rule("krynn")));
        var cok = new Module("cok", krynn, s => s.Register<IRule>(new Rule("cok")));
        var services = GameComposer.Compose(cok, s => s.Register<IRule>(new Rule("core")));

        Assert.Equal("cok", services.Get<IRule>().Name);
        Assert.Equal("cok", services.OwnerLayer<IRule>());
        Assert.Equal(["core", "krynn", "cok"], services.Layers);
    }

    [Fact]
    public void GameWithoutOverrideUsesNearestLowerLayer()
    {
        var krynn = new Module("krynn", null, s => s.Register<IRule>(new Rule("krynn")));
        var dkk = new Module("dkk", krynn, _ => { });
        var services = GameComposer.Compose(dkk, s => s.Register<IRule>(new Rule("core")));

        Assert.Equal("krynn", services.Get<IRule>().Name);
    }

    [Fact]
    public void SiblingGamesDoNotSeeEachOthersOverrides()
    {
        var krynn = new Module("krynn", null, s => s.Register<IRule>(new Rule("krynn")));
        var cok = new Module("cok", krynn, s => s.Register<IRule>(new Rule("cok")));
        var dkk = new Module("dkk", krynn, _ => { });

        _ = GameComposer.Compose(cok);
        Assert.Equal("krynn", GameComposer.Compose(dkk).Get<IRule>().Name);
    }

    [Fact]
    public void OverrideCanDelegateToTheServiceItReplaced()
    {
        var krynn = new Module("krynn", null, s => s.Register<IRule>(new Rule("krynn")));
        var cok = new Module("cok", krynn, s => s.Register<IRule>(
            sv => new Rule(sv.GetFromLayer<IRule>("krynn")!.Name + "+cok")));

        Assert.Equal("krynn+cok", GameComposer.Compose(cok).Get<IRule>().Name);
    }

    [Fact]
    public void MissingServiceThrowsOrReturnsNull()
    {
        var services = GameComposer.Compose(new Module("g", null, _ => { }));

        Assert.Null(services.TryGet<IRule>());
        Assert.Throws<InvalidOperationException>(() => services.Get<IRule>());
    }

    [Fact]
    public void RegisteringBeforeALayerOrReusingALayerNameFails()
    {
        var services = new GameServices();

        Assert.Throws<InvalidOperationException>(() => services.Register<IRule>(new Rule("x")));
        services.BeginLayer("a");
        Assert.Throws<InvalidOperationException>(() => services.BeginLayer("a"));
    }

    [Fact]
    public void FactoryRunsOnceAndCircularFactoriesAreRejected()
    {
        var calls = 0;
        var services = new GameServices();
        services.BeginLayer("a");
        services.Register<IRule>(_ => { calls++; return new Rule("once"); });
        _ = services.Get<IRule>();
        _ = services.Get<IRule>();
        Assert.Equal(1, calls);

        services.Register<Rule>(s => s.Get<Rule>());
        Assert.Throws<InvalidOperationException>(() => services.Get<Rule>());
    }
}
