using CoreLink.Controllers;
using Microsoft.AspNetCore.Mvc.Rendering;
using Newtonsoft.Json;
using System.Net.Http;
using System.Net.Http.Json;

public class PsgcService
{
    private readonly HttpClient _httpClient;

    public PsgcService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<SelectListItem>> GetRegionsAsync()
    {
        var response = await _httpClient.GetStringAsync("https://psgc.gitlab.io/api/regions/");
        var regions = JsonConvert.DeserializeObject<List<PsgcRegion>>(response);

        var items = regions
            .Select(r => new SelectListItem { Value = r.Code, Text = r.Name })
            .ToList();

        items.Insert(0, new SelectListItem { Value = "", Text = "Select Region" });
        return items;
    }

    public async Task<List<SelectListItem>> GetProvincesAsync(string regionCode)
    {
        if (string.IsNullOrEmpty(regionCode)) return new List<SelectListItem>();

        var response = await _httpClient.GetStringAsync($"https://psgc.gitlab.io/api/regions/{regionCode}/provinces/");
        var provinces = JsonConvert.DeserializeObject<List<PsgcProvince>>(response);

        return provinces
            .Select(p => new SelectListItem { Value = p.Code, Text = p.Name })
            .ToList();
    }

    public async Task<List<SelectListItem>> GetCitiesAsync(string provinceCode)
    {
        if (string.IsNullOrEmpty(provinceCode)) return new List<SelectListItem>();

        var response = await _httpClient.GetStringAsync($"https://psgc.gitlab.io/api/provinces/{provinceCode}/cities-municipalities/");
        var cities = JsonConvert.DeserializeObject<List<PsgcCity>>(response);

        return cities
            .Select(c => new SelectListItem { Value = c.Code, Text = c.Name })
            .ToList();
    }

    public async Task<List<SelectListItem>> GetBarangaysAsync(string cityCode)
    {
        if (string.IsNullOrEmpty(cityCode)) return new List<SelectListItem>();

        var response = await _httpClient.GetStringAsync($"https://psgc.gitlab.io/api/cities-municipalities/{cityCode}/barangays/");
        var barangays = JsonConvert.DeserializeObject<List<PsgcBarangay>>(response);

        return barangays
            .Select(b => new SelectListItem { Value = b.Code, Text = b.Name })
            .ToList();
    }

    private async Task<string> GetNameAsync<T>(string url, string code) where T : class
    {
        if (string.IsNullOrEmpty(code)) return string.Empty;

        var response = await _httpClient.GetStringAsync(url);
        var item = JsonConvert.DeserializeObject<T>(response);

        return item switch
        {
            PsgcRegion region => region.Name,
            PsgcProvince province => province.Name,
            PsgcCity city => city.Name,
            PsgcBarangay barangay => barangay.Name,
            _ => string.Empty
        };
    }

    public async Task<string> GetRegionName(string code) => await GetNameAsync<PsgcRegion>($"https://psgc.gitlab.io/api/regions/{code}/", code);
    public async Task<string> GetProvinceName(string code) => await GetNameAsync<PsgcProvince>($"https://psgc.gitlab.io/api/provinces/{code}/", code);
    public async Task<string> GetCityName(string code) => await GetNameAsync<PsgcCity>($"https://psgc.gitlab.io/api/cities-municipalities/{code}/", code);
    public async Task<string> GetBarangayName(string code) => await GetNameAsync<PsgcBarangay>($"https://psgc.gitlab.io/api/barangays/{code}/", code);

}

// ========== PSGC DTO Models ==========
public class PsgcRegion { public string Code { get; set; } = ""; public string Name { get; set; } = ""; }
public class PsgcProvince { public string Code { get; set; } = ""; public string Name { get; set; } = ""; }
public class PsgcCity { public string Code { get; set; } = ""; public string Name { get; set; } = ""; }
public class PsgcBarangay { public string Code { get; set; } = ""; public string Name { get; set; } = ""; }
