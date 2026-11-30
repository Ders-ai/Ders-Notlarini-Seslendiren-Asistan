using DersAsistani.Business.Abstract;
using DersAsistani.Business.Concrete;
using DersAsistani.Business.Options;
using DersAsistani.Core.Results;
using DersAsistani.DataAccess.Context;
using DersAsistani.DataAccess.Repositories.Concrete;
using DersAsistani.Entities.Documents;
using DersAsistani.Entities.Enums;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace DersAsistani.Tests;

/// <summary>Bölüm metni ucu ve yeniden işleme (FG-2, FG-5).</summary>
public class DocumentProcessingTests
{
    private readonly AppDbContext _db = TestDb.Create();
    private readonly FakeProcessingClient _client = new();
    private readonly DocumentService _sut;

    public DocumentProcessingTests()
    {
        _sut = new DocumentService(
            new EfDocumentRepository(_db), _db, new NoopStorage(), _client,
            new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())),
            Options.Create(new StorageOptions()));
    }

    [Fact]
    public async Task Basarisiz_belge_yeniden_isleme_kuyruguna_alinir()
    {
        var user = _db.AddUser("a@test");
        var doc = _db.AddDocument(user.Id);
        doc.Status = DocumentStatus.Failed;
        doc.ProcessingError = "PDF okunamadı";
        _db.SaveChanges();

        var result = await _sut.ReprocessAsync(user.Id, doc.Id);

        Assert.True(result.IsSuccess);
        Assert.Equal(DocumentStatus.Processing, result.Data!.Status);
        Assert.Null(doc.ProcessingError);
        Assert.Equal([doc.Id], _client.Requested);
    }

    [Fact]
    public async Task Baskasinin_belgesi_yeniden_islenemez()
    {
        var owner = _db.AddUser("a@test");
        var other = _db.AddUser("b@test");
        var doc = _db.AddDocument(owner.Id);

        var result = await _sut.ReprocessAsync(other.Id, doc.Id);

        Assert.Equal(ErrorType.NotFound, result.ErrorType);
        Assert.Empty(_client.Requested);
    }

    [Fact]
    public async Task Islenmemis_belgenin_bolumu_istenince_409_doner()
    {
        var user = _db.AddUser("a@test");
        var doc = _db.AddDocument(user.Id); // durum: Uploaded

        var result = await _sut.GetSectionAsync(user.Id, doc.Id, Guid.NewGuid());

        Assert.Equal(ErrorType.Conflict, result.ErrorType);
    }

    [Fact]
    public async Task Secilen_bolumun_metni_doner()
    {
        var user = _db.AddUser("a@test");
        var doc = _db.AddDocument(user.Id);
        doc.Status = DocumentStatus.Ready;
        var section = new DocumentSection { DocumentId = doc.Id, Title = "1. Giriş", Level = 1, Order = 0, Content = "Giriş metni." };
        _db.DocumentSections.Add(section);
        _db.SaveChanges();

        var result = await _sut.GetSectionAsync(user.Id, doc.Id, section.Id);

        Assert.True(result.IsSuccess);
        Assert.Equal("1. Giriş", result.Data!.Title);
        Assert.Equal("Giriş metni.", result.Data.Content);
    }

    private sealed class FakeProcessingClient : IAiProcessingClient
    {
        public List<Guid> Requested { get; } = [];

        public Task<bool> RequestDocumentProcessingAsync(Guid documentId, string storagePath, CancellationToken ct = default)
        {
            Requested.Add(documentId);
            return Task.FromResult(true);
        }
    }

    private sealed class NoopStorage : IFileStorage
    {
        public Task<string> SaveAsync(string relativePath, Stream content, CancellationToken ct = default) => Task.FromResult(relativePath);
        public Task DeleteAsync(string relativePath, CancellationToken ct = default) => Task.CompletedTask;
        public Task<Stream> OpenReadAsync(string relativePath, CancellationToken ct = default) => throw new FileNotFoundException();
    }
}
