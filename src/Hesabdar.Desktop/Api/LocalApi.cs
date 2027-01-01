using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Data.SqlClient;
using System.Text.Json;

namespace Hesabdar;

static class LocalApi
{
    public const string Header = "X-Hesabdar-Token";

    static string Diagnostic(Exception ex)
    {
        var prefix = ex is SqlException sql ? $"SQL {sql.Number}" : ex.GetType().Name;
        var message = System.Text.RegularExpressions.Regex.Replace(ex.Message, @"[\s\p{Cc}]+", " ").Trim();
        var details = $"{prefix}: {message}";
        return details.Length <= 320 ? details : details[..319] + "…";
    }

    public static WebApplication Create(string token, BackupRestoreService service, Func<string?> pick,
        Func<string?> drop, Func<string,bool> export, Func<string,string?> pickExcel)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        var gate = new SemaphoreSlim(1);
        var assembly = typeof(LocalApi).Assembly;
        var assets = assembly.GetManifestResourceNames().ToDictionary(n => n.Replace('\\','/'));
        var types = new FileExtensionContentTypeProvider();
        app.Use(async (ctx, next) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            ctx.Response.Headers.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'; object-src 'none'; base-uri 'none'";
            if (ctx.Request.Host.Host != "127.0.0.1")
            {
                ctx.Response.StatusCode = 403;
                return;
            }
            if (!ctx.Request.Path.StartsWithSegments("/api"))
            {
                await next();
                return;
            }
            if (ctx.Request.Headers[Header].ToString() != token)
            {
                ctx.Response.StatusCode = 401;
                return;
            }
            await gate.WaitAsync();
            try { await next(); }
            catch (Exception ex) when (!ctx.Response.HasStarted)
            {
                ctx.Response.StatusCode = 400;
                var error = ex switch
                {
                    LedgerException ledger => ledger.Message,
                    SqlException => "خطای SQL Server؛ نسخه، دسترسی و فایل پشتیبان را بررسی کنید.",
                    IOException or UnauthorizedAccessException => "دسترسی به فایل یا فضای دیسک را بررسی کنید.",
                    InvalidDataException => "نسخهٔ پشتیبان کامل پیدا نشد.",
                    _ => "عملیات انجام نشد. تنظیمات اتصال محلی را بررسی کنید."
                };
                await ctx.Response.WriteAsJsonAsync(new { error, code = ex.GetType().Name, details = Diagnostic(ex) });
            }
            finally { gate.Release(); }
        });
        app.MapGet("/api/state", () => service.State.Read().View());
        app.MapPost("/api/state", (AutoLoadPreference input) =>
        {
            var next = service.State.Read() with { AutoLoadLast = input.AutoLoadLast };
            service.State.Save(next);
            return next.View();
        });
        app.MapPost("/api/load-last", async () =>
        {
            var path = service.State.Read().LastBackupPath;
            if (!File.Exists(path))
                throw new LedgerException("فایل پشتیبان قبلی در مسیر ذخیره‌شده پیدا نشد.");
            return await service.Load(path);
        });
        app.MapPost("/api/connect", async (Settings settings) => new { server = await service.Connect(settings) });
        app.MapPost("/api/system/pick-backup-file", async () => pick() is string path ? await service.Load(path) : new { cancelled = true });
        app.MapPost("/api/drop", async () => await service.Load(drop() ?? throw new InvalidDataException()));
        SchemaInspector Current() => service.Inspector ?? throw new InvalidOperationException();
        var invoices = app.MapGroup("/api/invoices");
        InvoiceService Invoices() => new(Current());
        invoices.MapGet("/types", () => Invoices().Types());
        invoices.MapPost("", (InvoiceFilter filter) => Invoices().Search(filter));
        invoices.MapGet("/{facType}/{facCode}", async (string facType, string facCode) =>
            await Invoices().Detail(facType,facCode) is { } invoice ? Results.Ok(invoice)
                : Results.NotFound(new { error = "فاکتور پیدا نشد.", code = "InvoiceNotFound", details = "" }));
        invoices.MapPost("/batch", (InvoiceFilter filter) => Invoices().Batch(filter));
        invoices.MapPost("/export/excel", async (InvoiceFilter filter) =>
        {
            var records = await Invoices().Batch(filter);
            var path = pickExcel("invoices.xlsx");
            if (path != null) InvoiceExcel.Save(path, records);
            return new { saved = path != null };
        });
        var ledger = app.MapGroup("/api/ledger");
        ledger.MapGet("/customers", (string? q) => Current().Ledger.Customers(q));
        ledger.MapGet("/groups", () => Current().Ledger.Choices(false));
        ledger.MapGet("/brokers", () => Current().Ledger.Choices(true));
        ledger.MapPost("/report", (LedgerFilter filter) => Current().Ledger.Report(filter));
        ledger.MapPost("/export/excel", async (LedgerFilter filter) =>
        {
            var report = await Current().Ledger.Report(filter);
            var path = pickExcel("ledger.xlsx");
            if (path != null) LedgerExcel.Save(path, report, filter);
            return new { saved = path != null };
        });
        app.MapGet("/api/preview/{id:int}", (int id) => Current().Preview(id));
        app.MapPost("/api/export", () => new
        {
            saved = export(JsonSerializer.Serialize(Current().Tables, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }))
        });
        app.MapGet("/{**path}", (string? path) =>
        {
            var key = "wwwroot/" + (string.IsNullOrEmpty(path) ? "index.html" : path);
            return assets.TryGetValue(key, out var resource) && types.TryGetContentType(key, out var mime)
                ? Results.Stream(assembly.GetManifestResourceStream(resource)!, mime)
                : Results.NotFound();
        });
        return app;
    }
}
