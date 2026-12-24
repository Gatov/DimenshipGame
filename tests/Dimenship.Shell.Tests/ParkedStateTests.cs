using Dimenship.Shell;
using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class ParkedStateTests
{
    [Test]
    public void ReplacingTheWorld_DropsWhatSpokeOfIt_AndKeepsThePlayersOwn()
    {
        var parked = new ParkedState();
        parked.Park(new Trip("mission:1"));
        parked.Park(new Note("open on the pad"));
        var camera = parked.Get<Camera>();
        camera.Zoom = 3;

        parked.DropWorld();

        Assert.Multiple(() =>
        {
            Assert.That(parked.Find<Trip>(), Is.Null);
            Assert.That(parked.Find<Note>(), Is.Null);
            Assert.That(parked.Find<Camera>(), Is.SameAs(camera));
        });
    }

    [Test]
    public void AskedForTwice_ItIsMadeOnce_AndMadeAgainForTheNextWorld()
    {
        var parked = new ParkedState();
        var first = parked.Get(() => new Trip("mission:1"));

        Assert.That(parked.Get(() => new Trip("mission:2")), Is.SameAs(first));

        parked.DropWorld();

        Assert.That(parked.Get(() => new Trip("mission:2")).Id, Is.EqualTo("mission:2"));
    }

    [Test]
    public void ANoteLeftForAnotherView_IsReadOnce()
    {
        var parked = new ParkedState();
        parked.Park(new Note("reactor_a"));
        parked.Park(new Note("factory_a"));

        Assert.That(parked.Take<Note>()?.Text, Is.EqualTo("factory_a"), "the later one replaced the first");
        Assert.That(parked.Take<Note>(), Is.Null);
    }

    private sealed record Trip(string Id) : IParked
    {
        public static ParkedLifetime Lifetime => ParkedLifetime.World;
    }

    private sealed record Note(string Text) : IParked
    {
        public static ParkedLifetime Lifetime => ParkedLifetime.World;
    }

    private sealed class Camera : IParked
    {
        public static ParkedLifetime Lifetime => ParkedLifetime.Session;

        public int Zoom { get; set; }
    }
}
