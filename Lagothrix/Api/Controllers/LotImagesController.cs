using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using Dal;
using Dal.Entities.LotImage;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
public class LotImagesController : Controller
{
    private readonly NpgsqlDbContext _context;
    private readonly IConfiguration _config;

    public LotImagesController(
        NpgsqlDbContext context,
        IConfiguration config)
    {
        _context = context;
        _config = config;
    }

    [HttpGet]
    [Route("/api/lot/{lotId:guid}/images")]
    public async Task<IActionResult> GetAllByLotIdAsync(
        [FromRoute] Guid lotId,
        CancellationToken cancellationToken
        )
    {
        var lot = await _context.Lots.FindAsync([lotId], cancellationToken);
        if (lot == null) return NotFound(lotId);
        var paths = await Task.Run(() => _context.
            LotImages
            .Where(x => x.LotId == lotId)
            .Select(x => x.Url), cancellationToken);
        if (!paths.Any()) return NoContent();

        MemoryStream stream = new();
        var zipArchive = ZipFiles([.. paths], stream);

        return File(stream, "application/zip", "lot-images.zip");
    }

    private ZipArchive ZipFiles(IReadOnlyCollection<string> paths, MemoryStream stream)
    {
        ZipArchive archive = new(stream, ZipArchiveMode.Create, leaveOpen: true);
        foreach (var path in paths)
        {
            if (!System.IO.File.Exists(path)) continue;

            var entry = archive.CreateEntry(Path.GetFileName(path), CompressionLevel.Fastest);
            using var entryStream = entry.Open();
            using var fileStream = System.IO.File.OpenRead(path);
            fileStream.CopyTo(entryStream);
        }
        return archive;
    }

    [HttpPost]
    [Route("/api/lot/{lotId:guid}/images")]
    [AuthorizeLotManagement]
    public async Task<IActionResult> AddByLotIdAsync(
        [FromRoute] Guid lotId,
        IFormFileCollection images,
        CancellationToken cancellationToken
        )
    {
        var lot = await _context.Lots.FindAsync([lotId], cancellationToken);
        if (lot == null) return NotFound(lotId);
        var imagesUploadInfo = UploadFilesAsync(images, cancellationToken);
        var imageEntitesCount = _context.LotImages.Count(img => img.LotId == lotId);

        var imageEntities = imagesUploadInfo
            .Select((path, i) => new LotImageEntity()
            {
                Id = Guid.NewGuid(),
                Url = path,
                SortOrder = imageEntitesCount + i,
                Lot = lot!,
                LotId = lotId
            });
        await _context.LotImages.AddRangeAsync(
            imageEntities.ToBlockingEnumerable(cancellationToken),
            cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPut]
    [Route("/api/images/{id:guid}")]
    [AuthorizeLotManagement]
    public async Task<IActionResult> ChangeImageAsync(
        [FromRoute] Guid id,
        IFormFile image,
        CancellationToken cancellationToken
        )
    {
        var imageEntity = await _context.LotImages.FindAsync([id], cancellationToken);
        if (imageEntity == null) return NotFound();
        var path = await UploadFilesAsync([image], cancellationToken).SingleAsync(cancellationToken);
        imageEntity.Url = path;

        _context.LotImages.Update(imageEntity);
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(imageEntity);
    }

    [HttpDelete]
    [Route("/api/images/{id:guid}")]
    [AuthorizeLotManagement]
    public async Task<IActionResult> DeleteImageAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken
        )
    {
        var image = await _context.LotImages.FindAsync([id], cancellationToken);
        if (image == null) return NotFound();

        _context.LotImages.Remove(image);
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(image);
    }

    [HttpDelete]
    [Route("/api/lot/{lotId:guid}/images")]
    [AuthorizeLotManagement]
    public async Task<IActionResult> DeleteAllImagesFromLotAsync(
        [FromRoute] Guid lotId,
        CancellationToken cancellationToken
        )
    {
        _context.LotImages.RemoveRange(
            _context.LotImages.Where(x => x.LotId == lotId)
            );
        await _context.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async IAsyncEnumerable<string> UploadFilesAsync(
        IEnumerable<IFormFile> files,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        IConfigurationSection configSection = _config.GetSection("UploadConfig")
            ?? throw new KeyNotFoundException("Did not find UploadConfig section in IConfiguration.");
        string path = configSection["FileSavePath"] ?? throw new KeyNotFoundException("Did not find FileSavePath sesction in IConfiguration");
        double maxFileSizeMB = CastSection<double>(
            configSection,
            c => c.GetSection("MaxFileSizeMB"));
        var supportedFormats = CastSection<IReadOnlyCollection<string>>(
            configSection,
            c => c.GetSection("SupportedFormats"));
        Directory.CreateDirectory(path);
        foreach (var file in ValidateImages(files, supportedFormats, maxFileSizeMB))
        {
            var fileId = Guid.NewGuid();
            var fileExtension = Path.GetExtension(file.FileName);
            string fullPath = Path.Combine(path, fileId.ToString());

            using (var fileStream = new FileStream(Path.ChangeExtension(fullPath, fileExtension), FileMode.Create))
            {
                await file.CopyToAsync(fileStream, cancellationToken);
            }

            yield return fullPath;
        }
    }

    private T CastSection<T>(
        IConfigurationSection config,
        Func<IConfigurationSection, IConfigurationSection> sectionSelector)
    {
        var configSection = sectionSelector(config)
            ?? throw new KeyNotFoundException("Did not find supportedFormats in configuration.");
        var result = configSection.Get<T>();
        return result == null
            ? throw new InvalidCastException($"Unable to cast configuration supportedFormats {configSection.Path} to type {nameof(T)}")
            : result;
    }

    private static IEnumerable<IFormFile> ValidateImages(
        IEnumerable<IFormFile> files,
        IReadOnlyCollection<string> supportedFormats,
        double maxFileSizeMB)
    {
        supportedFormats = supportedFormats
            .Select(x => x[0] == '.' ? x : '.' + x)
            .ToHashSet();
        return files
            .Where(file =>
            {
                var extension = Path.GetExtension(file.FileName);
                return !string.IsNullOrWhiteSpace(extension)
                && file.Length <= maxFileSizeMB * 1000000
                && supportedFormats.Contains(extension);
            });
    }
}
