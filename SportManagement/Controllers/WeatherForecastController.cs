using Microsoft.AspNetCore.Mvc;
using SportManagement.Data;

namespace SportManagement.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class WeatherForecastController : ControllerBase
    {
        private readonly AppDbContext _context;

        // Tiêm AppDbContext vào Controller thông qua Dependency Injection
        public WeatherForecastController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet("check-connection")]
        public IActionResult CheckConnection()
        {
            try
            {
                // Thử kiểm tra xem có kết nối và kết nối được tới database hay không
                var canConnect = _context.Database.CanConnect();

                if (canConnect)
                {
                    return Ok(new { message = "Kết nối SQL Server thành công qua AppDbContext!" });
                }
                else
                {
                    return BadRequest(new { message = "Không thể kết nối đến SQL Server." });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Lỗi kết nối: " + ex.Message });
            }
        }
    }
}
