using Api.DtoHandlers;
using Dal;
using Logic;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace Api;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddDtoHandlers();
        builder.Services.AddLogic();
        builder.Services.AddDal(builder.Configuration.GetConnectionString("DefaultConnection"));

        builder.Services.AddControllers();
        builder.Services.AddSwaggerGen();

        builder.Services.AddLogging();

        builder.Services
        .AddAuthentication(o => o.DefaultScheme = IdentityConstants.ApplicationScheme)
        .AddIdentityCookies();
        builder.Services.AddAuthorization();
        //builder.Services.AddDataProtection()
        //    .PersistKeysToFileSystem(new DirectoryInfo(@"D:\lagothrix-protection-keys"))
        //    .SetApplicationName("LagothrixSwap");

        builder.Services.AddOptions();
        builder.Services
            //.Configure<UploadConfig>(
            //    builder.Configuration.GetSection("UploadConfig"))
            .Configure<IdentityOptions>(options => options.User.RequireUniqueEmail = true);

        builder.Services.ConfigureApplicationCookie(o =>
        {
            o.ExpireTimeSpan = TimeSpan.FromHours(8);
            o.Cookie.HttpOnly = true;
            o.LoginPath = "/api/auth/login";
            o.Cookie.Name = "AppAuthCookie";
        });


        var app = builder.Build();

        app.UseRouting();

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();

        if (app.Environment.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.Run();
    }
}
