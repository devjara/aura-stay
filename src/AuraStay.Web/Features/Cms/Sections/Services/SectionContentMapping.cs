using AuraStay.Web.Features.Cms.Blocks;
using AuraStay.Web.Features.Cms.Sections.Models;

namespace AuraStay.Web.Features.Cms.Sections.Services;

/// <summary>
/// Traduce entre el modelo del editor, que tiene todos los campos, y el record
/// del tipo de bloque, que guarda solo los suyos.
/// </summary>
public static class SectionContentMapping
{
    public static IBlockPayload ToPayload(string blockType, SectionContent content, Func<string, Guid?> imageId)
    {
        Guid? Image(string url) => url.Length == 0 ? null : imageId(url);

        return BlockTypes.Require(blockType).Payload.Name switch
        {
            nameof(VisualBlockV1) => new VisualBlockV1(content.Eyebrow, content.Headline, content.Description,
                content.ButtonText, content.Link, Image(content.ImageUrl), content.ImageAlt),
            nameof(TextBlockV1) => new TextBlockV1(content.Eyebrow, content.Headline, content.Description),
            nameof(CardsBlockV1) => new CardsBlockV1(content.Eyebrow, content.Headline, content.Description,
                content.Items.Select(i => new CardV1(i.Label, i.Title, i.Description, Image(i.ImageUrl), i.Link)).ToList()),
            nameof(FaqBlockV1) => new FaqBlockV1(content.Eyebrow, content.Headline, content.Description,
                content.Items.Select(i => new FaqEntryV1(i.Title, i.Description)).ToList()),
            nameof(AnnouncementBlockV1) => new AnnouncementBlockV1(content.Headline, content.Description,
                content.ButtonText, content.Link, content.StartsOn, content.EndsOn),
            var other => throw new InvalidOperationException($"Falta la traducción del editor para {other}.")
        };
    }

    public static SectionContent ToContent(IBlockPayload payload, Func<Guid, string> imageUrl)
    {
        string Url(Guid? id) => id is { } value ? imageUrl(value) : "";

        return payload switch
        {
            VisualBlockV1 v => new SectionContent
            {
                Eyebrow = v.Eyebrow, Headline = v.Headline, Description = v.Description,
                ButtonText = v.ButtonText, Link = v.Link, ImageUrl = Url(v.ImageId), ImageAlt = v.ImageAlt
            },
            TextBlockV1 t => new SectionContent { Eyebrow = t.Eyebrow, Headline = t.Headline, Description = t.Description },
            CardsBlockV1 c => new SectionContent
            {
                Eyebrow = c.Eyebrow, Headline = c.Headline, Description = c.Description,
                Items = c.Cards.Select(i => new SectionItem
                {
                    Label = i.Label, Title = i.Title, Description = i.Description, ImageUrl = Url(i.ImageId), Link = i.Link
                }).ToList()
            },
            FaqBlockV1 f => new SectionContent
            {
                Eyebrow = f.Eyebrow, Headline = f.Headline, Description = f.Description,
                Items = f.Entries.Select(e => new SectionItem { Title = e.Question, Description = e.Answer }).ToList()
            },
            AnnouncementBlockV1 a => new SectionContent
            {
                Headline = a.Message, Description = a.Description, ButtonText = a.LinkText, Link = a.Link,
                StartsOn = a.StartsOn, EndsOn = a.EndsOn
            },
            _ => throw new InvalidOperationException($"Falta la traducción del editor para {payload.GetType().Name}.")
        };
    }
}
