namespace tzer0mApi.Models.Chitter;

/// <summary>
/// A request to print a single HelloFresh meal label for an ingredients bag.
/// </summary>
/// <param name="Name">The meal name printed beside the number.</param>
/// <param name="Number">The recipe number printed large on the left.</param>
/// <param name="Guid">The guid encoded as the QR code.</param>
public record HelloFreshMealLabelPrintRequest(string Name, int Number, Guid Guid);