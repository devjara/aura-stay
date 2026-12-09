using System.Text.Json;
using AuraStay.Web.Features.Cms.Sections.Models;
using AuraStay.Web.Features.Cms.Sections.Services;
using Xunit;

namespace AuraStay.Tests.Cms;

public class SectionMockServiceTests
{
    [Fact]
    public async Task Seed_has_twelve_blocks_ten_published_and_two_pending_translations()
    {
        var store = new SectionMockService();
        var all = await store.AllAsync();
        var kpis = await store.KpisAsync();
        Assert.Equal(12, all.Count);
        Assert.Equal(22, all.Sum(b => b.Translations.Count));
        Assert.Equal(10, kpis.Published);
        Assert.Equal(100, kpis.SpanishCoverage);
        Assert.Equal(83, kpis.EnglishCoverage);
        Assert.Equal(2, all.Count(b => !b.IsComplete("en")));
        Assert.False(all.Single(b => b.SectionKey == "announcement_bar").Translation("es")!.IsPublished);
        Assert.Equal(6, SectionCatalog.Media.Count);
    }

    [Fact]
    public async Task Editing_a_snapshot_and_cancelling_does_not_change_the_store()
    {
        var store = new SectionMockService();
        var snapshot = (await store.AllAsync())[0];
        var original = snapshot.Translation("es")!.Content.Headline;
        snapshot.Translation("es")!.Content.Headline = "Cambio sin guardar";
        Assert.Equal(original, (await store.AllAsync())[0].Translation("es")!.Content.Headline);
    }

    [Fact]
    public async Task The_home_hero_cannot_be_deleted()
    {
        var store = new SectionMockService();
        var hero = (await store.AllAsync()).Single(b => b.IsProtected);
        Assert.False((await store.DeleteAsync(hero.Id)).Ok);
        Assert.Equal(12, (await store.AllAsync()).Count);
    }

    [Fact]
    public async Task Moving_a_block_only_changes_its_page_and_respects_edges()
    {
        var store = new SectionMockService();
        var before = await store.AllAsync();
        var hero = before.Single(b => b.IsProtected);
        Assert.False((await store.MoveAsync(hero.Id, -1)).Ok);
        Assert.True((await store.MoveAsync(hero.Id, 1)).Ok);
        var after = await store.AllAsync();
        Assert.Equal(2, after.Single(b => b.Id == hero.Id).SortOrder);
        Assert.Equal(before.Where(b => b.PageSlug != "home").Select(b => (b.Id, b.SortOrder)), after.Where(b => b.PageSlug != "home").Select(b => (b.Id, b.SortOrder)));
        Assert.Equal(new[] { 1, 2, 3, 4 }, after.Where(b => b.PageSlug == "home").Select(b => b.SortOrder));
    }

    [Fact]
    public async Task Duplicates_get_unique_keys_and_start_unpublished_in_both_languages()
    {
        var store = new SectionMockService();
        var hero = (await store.AllAsync()).Single(b => b.IsProtected);
        var first = (await store.DuplicateAsync(hero.Id)).Block!;
        var second = (await store.DuplicateAsync(hero.Id)).Block!;
        Assert.Equal("hero_2", first.SectionKey);
        Assert.Equal("hero_3", second.SectionKey);
        Assert.False(first.IsProtected);
        Assert.All(first.Translations.Values, t => Assert.False(t.IsPublished));
        Assert.Equal(10, (await store.KpisAsync()).Published);
    }

    [Fact]
    public async Task Creation_rejects_duplicate_language_but_can_prepare_a_missing_translation()
    {
        var store = new SectionMockService();
        Assert.False((await store.PrepareAsync(new("home", "hero", "Otra portada", "es", false))).Ok);
        var missing = await store.PrepareAsync(new("dining", "highlights", "Propuestas", "en", false));
        Assert.True(missing.Ok);
        Assert.Equal((await store.AllAsync()).Single(b => b.PageSlug == "dining" && b.SectionKey == "highlights").Id, missing.Block!.Id);
        Assert.Equal(12, (await store.AllAsync()).Count);
    }

    [Fact]
    public async Task A_new_block_is_not_inserted_until_content_is_saved()
    {
        var store = new SectionMockService();
        var prepared = await store.PrepareAsync(new("romance", "manifesto", "Celebraciones", "es", true));
        Assert.True(prepared.Ok);
        Assert.Equal(12, (await store.AllAsync()).Count);
        Assert.False((await store.SaveAsync(new(prepared.Block!, "es", true))).Ok);
        prepared.Block!.Translation("es")!.Content.Headline = "Una celebración a tu medida.";
        Assert.True((await store.SaveAsync(new(prepared.Block, "es", true))).Ok);
        Assert.Equal(13, (await store.AllAsync()).Count);
        Assert.Equal(11, (await store.KpisAsync()).Published);
    }

    [Fact]
    public async Task Completing_a_translation_updates_coverage_without_copying_spanish_text()
    {
        var store = new SectionMockService();
        var block = (await store.AllAsync()).First(b => !b.IsComplete("en"));
        var content = block.Translation("es")!.Content.Structure();
        Assert.Empty(content.Headline);
        Assert.All(content.Items, i => { Assert.Empty(i.Title); Assert.Empty(i.Description); });
        block.Translations["en"] = new() { LanguageCode = "en", Content = content };
        Assert.False((await store.SaveAsync(new(block, "en", true))).Ok);
        content.Headline = "Local seasonal flavors.";
        foreach (var item in content.Items) { item.Title = "Local experience"; item.Description = "Discover ingredients and stories from our region."; }
        Assert.True((await store.SaveAsync(new(block, "en", true))).Ok);
        Assert.Equal(92, (await store.KpisAsync()).EnglishCoverage);
    }

    [Fact]
    public async Task A_partial_draft_does_not_claim_translation_coverage_or_publication()
    {
        var store = new SectionMockService();
        var block = (await store.AllAsync()).First(b => !b.IsComplete("en"));
        block.Translations["en"] = new() { LanguageCode = "en", Content = block.Translation("es")!.Content.Structure() };
        block.Translation("en")!.Content.Headline = "Work in progress";
        Assert.True((await store.SaveAsync(new(block, "en", false))).Ok);
        Assert.Equal(83, (await store.KpisAsync()).EnglishCoverage);
        Assert.False((await store.SetPublishedAsync(block.Id, "en", true)).Ok);
    }

    [Fact]
    public async Task Saving_other_languages_preserves_them_and_serializes_panel_metadata()
    {
        var store = new SectionMockService();
        var block = (await store.AllAsync()).First();
        block.Translation("es")!.Content.Headline = "Una nueva forma de descansar.";
        block.Translation("en")!.Content.Headline = "A new way to rest.";
        Assert.True((await store.SaveAsync(new(block, "es", true))).Ok);
        var saved = (await store.AllAsync()).Single(b => b.Id == block.Id);
        Assert.Equal("A new way to rest.", saved.Translation("en")!.Content.Headline);
        using var json = JsonDocument.Parse(saved.Translation("es")!.ContentJson);
        Assert.Equal(block.Name, json.RootElement.GetProperty("panelName").GetString());
        Assert.False(json.RootElement.TryGetProperty("hasText", out _));
    }

    [Fact]
    public async Task Deletion_removes_all_languages_renumbers_and_records_the_update()
    {
        var store = new SectionMockService();
        var block = (await store.AllAsync()).Single(b => b.SectionKey == "manifesto");
        Assert.True((await store.DeleteAsync(block.Id)).Ok);
        Assert.DoesNotContain(await store.AllAsync(), b => b.Id == block.Id);
        Assert.Equal(new[] { 1, 2, 3 }, (await store.AllAsync()).Where(b => b.PageSlug == "home").Select(b => b.SortOrder));
        Assert.Equal("Administración", (await store.KpisAsync()).UpdatedBy);
    }

    [Theory]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,hello", false)]
    [InlineData("//example.com", false)]
    [InlineData("/\\example.com", false)]
    [InlineData("https://example.com/reservar", true)]
    [InlineData("/unidades", true)]
    [InlineData("#motor", true)]
    public void Link_validation_keeps_destinations_safe(string link, bool valid) => Assert.Equal(valid, SectionRules.IsSafeLink(link));

    [Fact]
    public void Invalid_dates_lengths_images_and_unknown_types_cannot_be_saved()
    {
        var content = new SectionContent { Headline = new string('x', 71), StartsOn = new(2030, 2, 2), EndsOn = new(2030, 1, 1), ImageUrl = "https://untrusted.example/image.jpg" };
        Assert.True(SectionRules.Validate("unknown", content, true).Count >= 4);
    }
}
