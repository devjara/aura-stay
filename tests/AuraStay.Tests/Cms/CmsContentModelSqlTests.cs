using AuraStay.Tests.Support.Fixtures;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AuraStay.Tests.Cms;

/// <summary>
/// El esquema del contenido del sitio contra SQL Server: lo que la base
/// rechaza por sí sola, sin depender del servicio. Una página y un bloque por prueba.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class CmsContentModelSqlTests(SqlTestDatabase database)
{
    /// <summary>
    /// Un borrador que no es JSON no llega a guardarse.
    /// </summary>
    [Fact]
    public async Task A_draft_that_is_not_json_is_rejected()
    {
        await WithBlockAsync(async blockId =>
        {
            await using var db = database.CreateContext();
            var content = await db.CmsBlockContents.SingleAsync(c => c.BlockId == blockId);
            content.DraftJson = "esto no es json";

            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Contains("CK_BlockContents_Draft", error.InnerException?.Message);
        });
    }

    /// <summary>
    /// SVG no entra en la biblioteca, por la misma razón que en los logos.
    /// </summary>
    [Fact]
    public async Task An_svg_is_not_accepted_as_media()
    {
        await using var db = database.CreateContext();
        db.MediaAssets.Add(new MediaAsset
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            FileName = "logo.svg",
            ContentType = "image/svg+xml",
            PublicId = "test/logo",
            SizeBytes = 1,
            Width = 1,
            Height = 1
        });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains("CK_MediaAssets_ContentType", error.InnerException?.Message);
    }

    /// <summary>
    /// Dos editores sobre el mismo borrador: el segundo en guardar recibe el
    /// conflicto en lugar de pisar al primero en silencio.
    /// </summary>
    [Fact]
    public async Task Two_editors_on_the_same_draft_do_not_overwrite_each_other()
    {
        await WithBlockAsync(async blockId =>
        {
            await using var first = database.CreateContext();
            await using var second = database.CreateContext();
            var mine = await first.CmsBlockContents.SingleAsync(c => c.BlockId == blockId);
            var theirs = await second.CmsBlockContents.SingleAsync(c => c.BlockId == blockId);

            mine.DraftJson = """{"title":"Primero"}""";
            await first.SaveChangesAsync();

            theirs.DraftJson = """{"title":"Segundo"}""";
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        });
    }

    /// <summary>
    /// Otra propiedad no ve la página, ni sus bloques, ni su contenido, ni sus referencias.
    /// </summary>
    [Fact]
    public async Task Another_property_sees_none_of_the_content()
    {
        await WithBlockAsync(async blockId =>
        {
            await using var other = Context(new OtherProperty());

            Assert.False(await other.CmsPages.AnyAsync());
            Assert.False(await other.CmsBlocks.AnyAsync(b => b.Id == blockId));
            Assert.False(await other.CmsBlockContents.AnyAsync(c => c.BlockId == blockId));
            Assert.False(await other.CmsBlockReferences.AnyAsync(r => r.BlockId == blockId));
        });
    }

    /// <summary>
    /// Borrar una página se lleva sus bloques, su contenido y sus referencias.
    /// </summary>
    [Fact]
    public async Task Deleting_a_page_removes_its_blocks_content_and_references()
    {
        var blockId = await CreateBlockAsync();

        await using (var db = database.CreateContext())
            await db.CmsPages.Where(p => p.Blocks.Any(b => b.Id == blockId)).ExecuteDeleteAsync();

        await using var check = database.CreateContext();
        Assert.False(await check.CmsBlocks.AnyAsync(b => b.Id == blockId));
        Assert.False(await check.CmsBlockContents.AnyAsync(c => c.BlockId == blockId));
        Assert.False(await check.CmsBlockReferences.AnyAsync(r => r.BlockId == blockId));
    }

    private async Task WithBlockAsync(Func<Guid, Task> body)
    {
        var blockId = await CreateBlockAsync();
        try
        {
            await body(blockId);
        }
        finally
        {
            await using var cleanup = database.CreateContext();
            await cleanup.CmsPages.Where(p => p.Blocks.Any(b => b.Id == blockId)).ExecuteDeleteAsync();
        }
    }

    /// <summary>
    /// Una página con un bloque en español que referencia una unidad sembrada.
    /// </summary>
    private async Task<Guid> CreateBlockAsync()
    {
        await using var db = database.CreateContext();
        var unitId = await db.Units.IgnoreQueryFilters().Where(u => u.PropertyId == SeedIds.Property).Select(u => u.Id).FirstAsync();
        var blockId = Guid.CreateVersion7();

        db.CmsPages.Add(new CmsPage
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            PageKey = $"test-{Guid.NewGuid():N}"[..20],
            Blocks =
            [
                new CmsBlock
                {
                    Id = blockId,
                    BlockKey = "hero",
                    BlockType = "hero",
                    Contents =
                    [
                        new CmsBlockContent
                        {
                            LanguageCode = "es",
                            DraftJson = """{"title":"Bienvenida"}""",
                            References = [new CmsBlockReference { RefKind = "unit", RefId = unitId }]
                        }
                    ]
                }
            ]
        });
        await db.SaveChangesAsync();
        return blockId;
    }

    private AppDbContext Context(ITenantContext tenant) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(database.ConnectionString).Options, tenant);

    private sealed class OtherProperty : ITenantContext
    {
        public Guid? PropertyId { get; } = Guid.NewGuid();
        public bool IsSuperAdmin => false;
    }
}
