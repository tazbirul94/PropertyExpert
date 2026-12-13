using System.Text.Json;
using DamageAssessment.Application.Common;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Validation;

/// <summary>
/// The <c>documents</c> array of a body, shared by intake and by adding documents (BL-60): same allowed values, case-sensitive,
/// duplicates allowed, at most 20 entries. Every bad entry is reported with its index.
/// </summary>
internal static class DocumentList
{
    private const int MaxDocuments = AssessmentRequest.MaxDocuments;

    internal static List<DocumentType> Read(JsonElement body, bool required, List<FieldError> errors)
    {
        var documents = new List<DocumentType>();
        if (!body.TryGetProperty("documents", out var element) || element.ValueKind == JsonValueKind.Null)
        {
            if (required)
            {
                errors.Add(new FieldError("documents", "Is required."));
            }

            return documents;
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            errors.Add(new FieldError("documents", "Must be an array."));
            return documents;
        }

        if (element.GetArrayLength() > MaxDocuments)
        {
            errors.Add(new FieldError("documents", $"At most {MaxDocuments} documents are allowed."));
            return documents;
        }

        if (required && element.GetArrayLength() == 0)
        {
            errors.Add(new FieldError("documents", "Must contain at least one document."));
            return documents;
        }

        var index = 0;
        foreach (var entry in element.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String && JsonFields.TryGetText(entry, out var text) && JsonFields.TryParseEnum<DocumentType>(text, out var type))
            {
                documents.Add(type);
            }
            else
            {
                errors.Add(new FieldError($"documents[{index}]", $"Must be one of: {string.Join(", ", Enum.GetNames<DocumentType>())} (case-sensitive)."));
            }

            index++;
        }

        return documents;
    }
}
