using MediatR;
using Wakil.Application.Common.Interfaces;
using Wakil.Domain.Entities;

namespace Wakil.Application.Features.Files;

public record UploadDocumentCommand(Guid TenantId, string FileName, Stream Content)
    : IRequest<UploadDocumentResult>;

public record UploadDocumentResult(bool Success, string? Error, Guid DocumentId, int ChunkCount);

public class UploadDocumentHandler : IRequestHandler<UploadDocumentCommand, UploadDocumentResult>
{
    private readonly IDocumentRepository _documents;
    private readonly IUnitOfWork _uow;
    private readonly IPdfTextExtractor _pdf;

    public UploadDocumentHandler(IDocumentRepository documents, IUnitOfWork uow, IPdfTextExtractor pdf)
    {
        _documents = documents;
        _uow = uow;
        _pdf = pdf;
    }

    public async Task<UploadDocumentResult> Handle(UploadDocumentCommand cmd, CancellationToken ct)
    {
        string text;
        try
        {
            text = _pdf.ExtractText(cmd.Content);
        }
        catch
        {
            return new(false, "Could not read this PDF. Make sure it is a real text PDF, not a scanned image.", Guid.Empty, 0);
        }
        if (string.IsNullOrWhiteSpace(text))
            return new(false, "No text found in the PDF.", Guid.Empty, 0);

        var chunks = _pdf.Chunk(text);
        var doc = new Document
        {
            TenantId = cmd.TenantId,
            FileName = cmd.FileName,
            ChunkCount = chunks.Count
        };
        _documents.Add(doc);
        _documents.AddChunks(chunks.Select((t, i) => new Chunk
        {
            TenantId = cmd.TenantId, DocumentId = doc.Id, Ordinal = i, Text = t
        }));
        await _uow.SaveChangesAsync(ct);
        return new(true, null, doc.Id, chunks.Count);
    }
}

public record DocumentDto(Guid Id, string FileName, int ChunkCount, DateTime UploadedAt);

public record ListDocumentsQuery(Guid TenantId) : IRequest<List<DocumentDto>>;

public class ListDocumentsHandler : IRequestHandler<ListDocumentsQuery, List<DocumentDto>>
{
    private readonly IDocumentRepository _documents;
    public ListDocumentsHandler(IDocumentRepository documents) => _documents = documents;

    public async Task<List<DocumentDto>> Handle(ListDocumentsQuery q, CancellationToken ct)
        => (await _documents.List(q.TenantId, ct))
            .Select(d => new DocumentDto(d.Id, d.FileName, d.ChunkCount, d.UploadedAt))
            .ToList();
}

public record ChunkDto(int Ordinal, string Text);

// The stored text of one document, so the owner can see what the agent actually reads.
public record GetDocumentChunksQuery(Guid TenantId, Guid DocumentId) : IRequest<List<ChunkDto>?>;

public class GetDocumentChunksHandler : IRequestHandler<GetDocumentChunksQuery, List<ChunkDto>?>
{
    private readonly IDocumentRepository _documents;
    public GetDocumentChunksHandler(IDocumentRepository documents) => _documents = documents;

    public async Task<List<ChunkDto>?> Handle(GetDocumentChunksQuery q, CancellationToken ct)
    {
        var doc = await _documents.ById(q.TenantId, q.DocumentId, ct);
        if (doc is null) return null;
        var chunks = await _documents.ChunksForDocument(doc.Id, ct);
        return chunks.OrderBy(c => c.Ordinal).Select(c => new ChunkDto(c.Ordinal, c.Text)).ToList();
    }
}

public record DeleteDocumentCommand(Guid TenantId, Guid DocumentId) : IRequest<bool>;

public class DeleteDocumentHandler : IRequestHandler<DeleteDocumentCommand, bool>
{
    private readonly IDocumentRepository _documents;
    private readonly IUnitOfWork _uow;

    public DeleteDocumentHandler(IDocumentRepository documents, IUnitOfWork uow)
    {
        _documents = documents;
        _uow = uow;
    }

    public async Task<bool> Handle(DeleteDocumentCommand cmd, CancellationToken ct)
    {
        var doc = await _documents.ById(cmd.TenantId, cmd.DocumentId, ct);
        if (doc is null) return false;
        _documents.RemoveChunksFor(doc.Id);
        _documents.Remove(doc);
        await _uow.SaveChangesAsync(ct);
        return true;
    }
}
