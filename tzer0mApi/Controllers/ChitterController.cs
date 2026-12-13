using Microsoft.AspNetCore.Mvc;
using tzer0mApi.Models.Chitter;
using tzer0mApi.Models.News;
using tzer0mApi.Services.Chitter;
using tzer0mApi.Services.News;

namespace tzer0mApi.Controllers;

/// <summary>
/// Handles print jobs for the Aures ODP 333 receipt printer.
/// </summary>
/// <param name="printService">The service used to render and send print jobs.</param>
/// <param name="quoteService">The service used to pick a random motivational quote or Chinese proverb.</param>
/// <param name="packingListService">The service used to build the packing list text.</param>
/// <param name="newsService">The service used to fetch the top news headline.</param>
[ApiController]
[Route("Chitter")]
public class ChitterController(ChitterPrintService printService, QuoteService quoteService, PackingListService packingListService, NewsService newsService) : ControllerBase
{
    /// <summary>
    /// The maximum size, in bytes, of an uploaded image.
    /// </summary>
    private const long MaxImageBytes = 15 * 1024 * 1024;

    /// <summary>
    /// Renders the given text (with a divider-and-timestamp footer) and prints it.
    /// </summary>
    /// <param name="text">The plain text to print, sent as the raw request body.</param>
    /// <returns>200 on success, or 502 if the printer could not be reached.</returns>
    [HttpPost("Text", Name = "Print Text")]
    public async Task<IActionResult> PrintText([FromBody] string text)
    {
        // Validate that the request body contains non-empty text.
        if (string.IsNullOrWhiteSpace(text))
            return BadRequest(new { error = "Request body must contain non-empty text." });

        // Validate that the request body does not exceed 1024 characters.
        if (text.Length > 1024)
            return StatusCode(413, new { error = "Request body must not exceed 1024 characters." });

        // Send the text to the print service and check if it was sent successfully.
        bool sent = await printService.PrintTextAsync(text);
        if (!sent)
            return StatusCode(502, new { error = "Failed to reach printer." });

        // Return a success response indicating that the text was sent to the printer.
        return Ok(new { message = "Sent to printer" });
    }

    /// <summary>
    /// Resizes, dithers, and prints the given image.
    /// </summary>
    /// <param name="image">The image file, sent as multipart/form-data under the field name "image".</param>
    /// <returns>200 on success, 400 if the upload is missing/invalid, 413 if it's too large, or 502 if the printer could not be reached.</returns>
    [HttpPost("Image", Name = "Print Image")]
    public async Task<IActionResult> PrintImage(IFormFile? image)
    {
        // Validate that the request contains a non-empty image file.
        if (image is null || image.Length == 0)
            return BadRequest(new { error = "Request must contain a non-empty image file." });

        // Validate that the file does not exceed the maximum upload size.
        if (image.Length > MaxImageBytes)
            return StatusCode(413, new { error = $"Image must not exceed {MaxImageBytes / (1024 * 1024)} MB." });

        // Validate that the file is actually an image, based on its declared content type.
        if (string.IsNullOrEmpty(image.ContentType) || !image.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { error = "Uploaded file must be an image." });

        // Send the image to the print service and check if it was sent successfully.
        bool sent;
        await using (Stream stream = image.OpenReadStream())
        {
            try
            {
                sent = await printService.PrintImageAsync(stream);
            }
            catch (InvalidOperationException)
            {
                return BadRequest(new { error = "Could not read the uploaded image - is it a valid image file?" });
            }
        }

        // If the print service failed to send the image to the printer, return a 502 Bad Gateway response.
        if (!sent)
            return StatusCode(502, new { error = "Failed to reach printer." });

        // Return a success response indicating that the image was sent to the printer.
        return Ok(new { message = "Sent to printer" });
    }

    /// <summary>
    /// Picks a random motivational quote and prints it, formatted as the quote followed by its author.
    /// </summary>
    /// <returns>200 on success, or 502 if the printer could not be reached.</returns>
    [HttpPost("Quote", Name = "Print Quote")]
    public async Task<IActionResult> PrintQuote()
    {
        // Pick a random quote and format it for printing.
        MotivationalQuote quote = quoteService.GetRandomQuote();
        string text = $"\"{quote.Quote}\"\n\n— {quote.Author}";

        // Send the text to the print service and check if it was sent successfully.
        bool sent = await printService.PrintTextAsync(text);
        if (!sent)
            return StatusCode(502, new { error = "Failed to reach printer." });

        // Return a success response indicating that the quote was sent to the printer.
        return Ok(new { message = "Sent to printer" });
    }

    /// <summary>
    /// Picks a random Chinese proverb and prints it, with the Chinese text followed by its English translation.
    /// </summary>
    /// <returns>200 on success, or 502 if the printer could not be reached.</returns>
    [HttpPost("Proverb", Name = "Print Proverb")]
    public async Task<IActionResult> PrintProverb()
    {
        // Pick a random proverb and format it for printing.
        ChineseProverb proverb = quoteService.GetRandomProverb();
        string text = $"{proverb.Chinese}\n{proverb.English}";

        // Send the text to the print service and check if it was sent successfully.
        bool sent = await printService.PrintTextAsync(text);
        if (!sent)
            return StatusCode(502, new { error = "Failed to reach printer." });

        // Return a success response indicating that the proverb was sent to the printer.
        return Ok(new { message = "Sent to printer" });
    }

    /// <summary>
    /// Fetches the top news story and prints its headline in bold with the summary below it.
    /// </summary>
    /// <returns>200 on success, 502 if the news feed or the printer could not be reached.</returns>
    [HttpPost("Headline", Name = "Print Headline")]
    public async Task<IActionResult> PrintHeadline()
    {
        // Fetch the top story, treating any feed failure as an unreachable upstream.
        NewsItem story;
        try
        {
            story = await newsService.GetTopStoryAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException)
        {
            return StatusCode(502, new { error = "Failed to fetch the news headline." });
        }

        // Format the story for printing, with the headline in bold and the summary on the line below, leaving out the summary if the feed gave none.
        string text = string.IsNullOrWhiteSpace(story.Description) ? $"**{story.Title}**" : $"**{story.Title}**\n{story.Description}";

        // Send the text to the print service and check if it was sent successfully.
        bool sent = await printService.PrintTextAsync(text);
        if (!sent)
            return StatusCode(502, new { error = "Failed to reach printer." });

        // Return a success response indicating that the headline was sent to the printer.
        return Ok(new { message = "Sent to printer" });
    }

    /// <summary>
    /// Builds and prints the packing list, including the International and/or Skiing sections when requested.
    /// </summary>
    /// <param name="international">Whether to include the International section. Forced true when <paramref name="skiing"/> is true, since skiing trips are always international here.</param>
    /// <param name="skiing">Whether to include the Skiing section.</param>
    /// <returns>200 on success, or 502 if the printer could not be reached.</returns>
    [HttpPost("PackingList", Name = "Print Packing List")]
    public async Task<IActionResult> PrintPackingList([FromQuery] bool international = false, [FromQuery] bool skiing = false)
    {
        // Skiing implies International, regardless of what was passed for it.
        string text = packingListService.BuildText(international || skiing, skiing);

        // Send the text to the print service and check if it was sent successfully.
        bool sent = await printService.PrintTextAsync(text);
        if (!sent)
            return StatusCode(502, new { error = "Failed to reach printer." });

        // Return a success response indicating that the packing list was sent to the printer.
        return Ok(new { message = "Sent to printer" });
    }

    /// <summary>
    /// Renders and prints one label per guid - the same heading text on each, with a distinct QR code - for tagging a batch of identical frozen meal containers.
    /// </summary>
    /// <param name="request">The heading text and the guids to encode, one physical label per guid.</param>
    /// <returns>200 on success, 400 if the request is invalid, or 502 if the printer could not be reached.</returns>
    [HttpPost("MealLabels", Name = "Print Meal Labels")]
    public async Task<IActionResult> PrintMealLabels([FromBody] MealLabelPrintRequest request)
    {
        // Validate that the heading text is non-empty.
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { error = "Request must contain non-empty name text." });

        // Validate that at least one guid was given.
        if (request.Guids is null || request.Guids.Count == 0)
            return BadRequest(new { error = "Request must contain at least one guid." });

        // Validate that no more than a sane number of labels are printed in one job.
        if (request.Guids.Count > 20)
            return StatusCode(413, new { error = "Request must not exceed 20 labels." });

        // Send the labels to the print service and check if they were sent successfully.
        bool sent = await printService.PrintMealLabelsAsync(request.Name, request.Guids);
        if (!sent)
            return StatusCode(502, new { error = "Failed to reach printer." });

        // Return a success response indicating that the labels were sent to the printer.
        return Ok(new { message = "Sent to printer" });
    }

    /// <summary>
    /// Renders and prints a single HelloFresh meal label - a QR code, with the recipe number large beside the meal name - for tagging an ingredients bag.
    /// </summary>
    /// <param name="request">The meal name, recipe number and guid to encode.</param>
    /// <returns>200 on success, 400 if the request is invalid, or 502 if the printer could not be reached.</returns>
    [HttpPost("HelloFreshMealLabel", Name = "Print HelloFresh Meal Label")]
    public async Task<IActionResult> PrintHelloFreshMealLabel([FromBody] HelloFreshMealLabelPrintRequest request)
    {
        // Validate that the name is non-empty.
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { error = "Request must contain non-empty name text." });

        // Validate that the recipe number is positive.
        if (request.Number < 1)
            return BadRequest(new { error = "Request must contain a number of at least 1." });

        // Validate that a guid was given.
        if (request.Guid == Guid.Empty)
            return BadRequest(new { error = "Request must contain a guid." });

        // Send the label to the print service and check if it was sent successfully.
        bool sent = await printService.PrintHelloFreshMealLabelAsync(request.Name, request.Number, request.Guid);
        if (!sent)
            return StatusCode(502, new { error = "Failed to reach printer." });

        // Return a success response indicating that the label was sent to the printer.
        return Ok(new { message = "Sent to printer" });
    }
}