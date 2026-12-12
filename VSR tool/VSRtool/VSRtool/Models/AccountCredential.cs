namespace VSRtool.Models;

public class AccountCredential
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool RememberMe { get; set; } = true;
    public bool AutoLogin { get; set; } = false;
    public string ApiUrl { get; set; } = "https://baocao.hatinh.gov.vn/ioc/RestService";
}
