using System.Diagnostics.Eventing.Reader;
using System.IO.Compression;
using Api.DTOs.LotImage.Response;
using Dal;
using Dal.Entities;
using Dal.Entities.Lot;
using Dal.Entities.LotImage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("/api")]
public class LotImagesController : Controller
{
    private readonly NpgsqlDbContext _context;
    private readonly IConfiguration _config;
    private readonly UserManager<UserEntity> _userManager;

    public LotImagesController(
        NpgsqlDbContext context,
        IConfiguration config,
        UserManager<UserEntity> userManager)
    {
        _context = context;
        _config = config;
        _userManager = userManager;
    }

    [HttpGet]
    [Route("lot/{id:guid}/images")]
    public async Task<IActionResult> GetAllByLotIdAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        var lot = await _context.Lots
            .Include(lot => lot.Images)
            .FirstOrDefaultAsync(lot => lot.Id == id, cancellationToken);
        var user = await _userManager.GetUserAsync(User);
        if (lot == null || lot.Status != LotStatus.Active && (user == null || user.Id != lot.UserId))
            return NotFound(new { LotId = id });
        IReadOnlyCollection<LotImageEntity> images = [.. lot.Images];
        if (images.Count == 0) return NoContent();

        MemoryStream stream = new();
        var archive = ZipFiles([.. images.Select(img => img.Url)], stream);
        archive.Dispose();
        stream.Position = 0;
        return File(stream, "application/zip", "lot-images.zip");
    }

    [HttpGet]
    [Route("lot/{id:guid}/images/info")]
    public async Task<IActionResult> GetImagesInfoByLotIdAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        var lot = await _context.Lots
            .Include(lot => lot.Images)
            .FirstOrDefaultAsync(lot => lot.Id == id, cancellationToken);
        var user = await _userManager.GetUserAsync(User);
        if (lot == null || lot.Status != LotStatus.Active && (user == null || user.Id != lot.UserId))
            return NotFound(new { LotId = id });
        IReadOnlyCollection<LotImageEntity> images = [.. lot.Images];
        if (images.Count == 0) return NoContent();

        LotImagesListResponse imagesResponse = new([.. images.Select(LotImageResponse.FromEntity)]);
        return Ok(imagesResponse);
    }


    private static ZipArchive ZipFiles(IReadOnlyCollection<string> paths, MemoryStream stream)
    {
        ZipArchive archive = new(stream, ZipArchiveMode.Create, leaveOpen: true);
        foreach (var pathUnix in paths)
        {
            var fullPath = Path.GetFullPath(pathUnix);
            if (!System.IO.File.Exists(fullPath)) continue;

            var entry = archive.CreateEntry(Path.GetFileName(fullPath), CompressionLevel.Fastest);
            using var entryStream = entry.Open();
            using var fileStream = System.IO.File.OpenRead(fullPath);
            fileStream.CopyTo(entryStream);
        }
        return archive;
    }

    [HttpPost]
    [Route("lot/{id:guid}/images")]
    [AuthorizeLotManagement("id")]
    public async Task<IActionResult> AddByLotIdAsync(
        [FromRoute] Guid id,
        IFormFileCollection images,
        CancellationToken cancellationToken)
    {
        var lot = await _context.Lots.FindAsync([id], cancellationToken);
        if (lot == null) return NotFound(new { LotId = id });
        var imagesUploadInfo = await UploadFilesAsync(images, cancellationToken);
        var imageEntites = _context.LotImages.Where(img => img.LotId == id);
        int imageEntitiesCount;
        if (await imageEntites.AnyAsync(cancellationToken))
            imageEntitiesCount = await imageEntites.MaxAsync(img => img.SortOrder + 1, cancellationToken);
        else imageEntitiesCount = 0;

            var imageEntities = imagesUploadInfo
                .Select((path, i) => new LotImageEntity()
                {
                    Id = Guid.NewGuid(),
                    Url = path,
                    SortOrder = imageEntitiesCount + i,
                    Lot = lot!,
                    LotId = id
                })
                .ToArray();

        await _context.LotImages.AddRangeAsync(
            imageEntities,
            cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        IReadOnlyCollection<LotImageResponse> lotImagesResponse = [..
            imageEntities.Select(LotImageResponse.FromEntity)
            ];
        return Ok(new LotImagesListResponse(lotImagesResponse));
    }

    [HttpPut]
    [Route("images/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> ChangeImageAsync(
        [FromRoute] Guid id,
        IFormFile newImage,
        CancellationToken cancellationToken)
    {
        var image = await _context.LotImages
            .Include(img => img.Lot)
            .FirstOrDefaultAsync(img => img.Id == id, cancellationToken);
        if (image == null) return NotFound(new { ImageId = id });
        if ((await _userManager.GetUserAsync(User))!.Id != image.Lot.UserId)
            return Forbid();

        var path = (await UploadFilesAsync([newImage], cancellationToken)).Single();

        var imgPath = Path.GetFullPath(image.Url);
        System.IO.File.Delete(imgPath);
        image.Url = path;

        await _context.SaveChangesAsync(cancellationToken);

        return Ok(LotImageResponse.FromEntity(image));
    }

    [HttpDelete]
    [Route("images/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> DeleteImageAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        var image = await _context.LotImages
            .Include(img => img.Lot)
            .FirstOrDefaultAsync(img => img.Id == id, cancellationToken);
        if (image == null) return NotFound();
        if ((await _userManager.GetUserAsync(User))!.Id != image.Lot.UserId)
            return Forbid();

        _context.LotImages.Remove(image);
        await _context.SaveChangesAsync(cancellationToken);

        var imgPath = Path.GetFullPath(image.Url);
        System.IO.File.Delete(imgPath);

        return NoContent();
    }

    [HttpDelete]
    [Route("lot/{id:guid}/images")]
    [AuthorizeLotManagement("id")]
    public async Task<IActionResult> DeleteAllImagesFromLotAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        IReadOnlyCollection<LotImageEntity> deletedImages = [..
            _context.LotImages.Where(x => x.LotId == id)
            ];
        _context.LotImages.RemoveRange(deletedImages);
        await _context.SaveChangesAsync(cancellationToken);

        foreach (var image in deletedImages)
        {
            var imgPath = Path.GetFullPath(image.Url);
            System.IO.File.Delete(imgPath);
        }

        return NoContent();
    }

    private record struct FileSaveInfo(
        string Path,
        double MaxFileSizeMB,
        HashSet<string> SupportedFormats)
    {
        public static FileSaveInfo FromConfig(IConfigurationSection uploadConfigSection)
        {
            ArgumentNullException.ThrowIfNull(uploadConfigSection, nameof(uploadConfigSection));

            string path = uploadConfigSection["FileSavePath"]
                ?? throw new KeyNotFoundException("Did not find FileSavePath sesction in IConfiguration");
            double maxFileSizeMB = CastSection<double>(
                uploadConfigSection,
                c => c.GetSection("MaxFileSizeMB"));
            var supportedFormats = CastSection<HashSet<string>>(
                uploadConfigSection,
                c => c.GetSection("SupportedFormats"));
            return new(path, maxFileSizeMB, supportedFormats);
        }

        private static T CastSection<T>(
            IConfigurationSection config,
            Func<IConfigurationSection, IConfigurationSection> sectionSelector)
        {
            var configSection = sectionSelector(config)
                ?? throw new KeyNotFoundException("Could not find specified section in configuration.");
            var result = configSection.Get<T>();
            return result == null
                ? throw new InvalidCastException($"Unable to cast configuration section {configSection.Path} to type {nameof(T)}")
                : result;
        }
    }

    private async Task<IReadOnlyCollection<string>> UploadFilesAsync(
        IReadOnlyCollection<IFormFile> files,
        CancellationToken cancellationToken)
    {
        var fileSaveInfo = await Task.Run(() =>
            FileSaveInfo.FromConfig(_config.GetSection("UploadConfig")));
        Directory.CreateDirectory(fileSaveInfo.Path);

        var savePaths = new string[files.Count];
        int savePathIndex = 0;
        foreach (var file in ValidateImages(
            files,
            fileSaveInfo.SupportedFormats,
            fileSaveInfo.MaxFileSizeMB))
        {
            var fileExtension = Path.GetExtension(file.FileName);
            string fullPath = Path.Combine(fileSaveInfo.Path, Guid.NewGuid().ToString());

            var fullPathWithExtension = Path.ChangeExtension(fullPath, fileExtension);
            await using (var fileStream = new FileStream(
                fullPathWithExtension,
                FileMode.Create))
            {
                await file.CopyToAsync(fileStream, cancellationToken);
            }

            savePaths[savePathIndex++] = fullPathWithExtension;
        }
        return savePaths;
    }

    private static IEnumerable<IFormFile> ValidateImages(
        IEnumerable<IFormFile> files,
        HashSet<string> supportedFormats,
        double maxFileSizeMB)
    {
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
