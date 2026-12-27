using AuraStay.Web.Features.Dashboard;
using Xunit;

namespace AuraStay.Tests.Dashboard;

/// <summary>La cabaña ilustrada que le toca a cada unidad en el panel.</summary>
public class CabinArtTests
{
    private static readonly Guid[] Units = Enumerable.Range(1, 7).Select(i => new Guid(i, 0, 0, new byte[8])).ToArray();

    /// <summary>El directorio y el detalle reciben la lista en órdenes distintos y enseñan el mismo dibujo.</summary>
    [Fact]
    public void Every_unit_keeps_its_cabin_whatever_the_list_order()
    {
        var directory = CabinArt.Assign(Units);

        Assert.All(Units, id => Assert.Equal(directory[id], CabinArt.For(id, Units.Reverse())));
    }

    /// <summary>Dar de alta una unidad no le cambia el dibujo a las que ya estaban.</summary>
    [Fact]
    public void Adding_a_newer_unit_does_not_change_the_others()
    {
        var before = CabinArt.Assign(Units[..5]);
        var after = CabinArt.Assign(Units);

        Assert.All(Units[..5], id => Assert.Equal(before[id], after[id]));
        Assert.Equal(5, before.Values.Distinct().Count());
    }

    /// <summary>Los cinco dibujos existen en la carpeta publicada.</summary>
    [Fact]
    public void The_cabins_exist_on_disk()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "AuraStay.sln"))) root = root.Parent;
        Assert.NotNull(root);

        Assert.All(CabinArt.Assign(Units).Values, path =>
            Assert.True(File.Exists(Path.Combine(root.FullName, "src", "AuraStay.Web", "wwwroot", path.TrimStart('/'))), path));
    }
}
