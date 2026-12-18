namespace DealerTrack.Web.Controllers;

[AllowAnonymous]
[IgnoreAntiforgeryToken]
public sealed class ErrorController : Controller
{
    [AcceptVerbs("GET", "POST", Route = "/error/{statusCode:int}")]
    public IActionResult Index(int statusCode)
    {
        var effective = statusCode is >= 400 and <= 599 ? statusCode : StatusCodes.Status500InternalServerError;
        Response.StatusCode = effective;
        var (title, message) = Describe(effective);
        var correlationId = HttpContext.Items[CorrelationIdMiddleware.ItemKey] as string ?? HttpContext.TraceIdentifier;
        return View("Index", new ErrorPageViewModel
        {
            StatusCode = effective,
            Title = title,
            Message = message,
            CorrelationId = correlationId
        });
    }

    private static (string Title, string Message) Describe(int statusCode) => statusCode switch
    {
        400 => ("Permintaan tidak valid", "Data yang dikirim tidak valid atau sesi formulir sudah kedaluwarsa. Muat ulang halaman lalu coba lagi."),
        401 => ("Perlu masuk", "Sesi Anda belum terautentikasi. Silakan masuk kembali."),
        403 => ("Akses ditolak", "Anda tidak memiliki akses untuk membuka halaman atau menjalankan aksi ini."),
        404 => ("Tidak ditemukan", "Halaman atau data yang Anda cari tidak ditemukan."),
        409 => ("Konflik data", "Data telah berubah atau bertentangan dengan permintaan. Muat ulang halaman lalu coba lagi."),
        413 => ("Permintaan terlalu besar", "Ukuran data yang dikirim melebihi batas yang diizinkan."),
        429 => ("Terlalu banyak permintaan", "Batas percobaan tercapai. Tunggu beberapa saat lalu coba lagi."),
        >= 500 => ("Terjadi kesalahan pada server", "Permintaan tidak dapat diproses saat ini. Coba lagi beberapa saat lagi."),
        _ => ("Permintaan tidak dapat diproses", "Terjadi kondisi yang tidak diharapkan. Coba lagi.")
    };
}
