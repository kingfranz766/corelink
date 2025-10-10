$(document).ready(function () {

    // Region -> Province
    $("#RegionCode").change(function () {
        var regionCode = $(this).val();
        var $province = $("#ProvinceCode");
        var $loader = $("#provinceLoader");

        $("#CityCode").html('<option value="">Select Province first</option>').prop("disabled", true);
        $("#BarangayCode").html('<option value="">Select City first</option>').prop("disabled", true);

        if (!regionCode) {
            $province.html('<option value="">Select Region first</option>').prop("disabled", true);
            return;
        }

        $loader.removeClass("d-none");
        $province.prop("disabled", true);

        $.getJSON("/Register/GetProvinces", { regionCode: regionCode })
            .done(function (data) {
                $province.empty().append('<option value="">Select Province</option>');
                $.each(data, function (i, item) {
                    $province.append($('<option>', { value: item.value, text: item.text }));
                });
                $province.prop("disabled", false);
            })
            .fail(function () {
                $province.html('<option value="">Error loading provinces</option>');
            })
            .always(function () {
                $loader.addClass("d-none");
            });
    });

    // Province -> City
    $("#ProvinceCode").change(function () {
        var provinceCode = $(this).val();
        var $city = $("#CityCode");
        var $loader = $("#cityLoader");

        $("#BarangayCode").html('<option value="">Select City first</option>').prop("disabled", true);

        if (!provinceCode) {
            $city.html('<option value="">Select Province first</option>').prop("disabled", true);
            return;
        }

        $loader.removeClass("d-none");
        $city.prop("disabled", true);

        $.getJSON("/Register/GetCities", { provinceCode: provinceCode })
            .done(function (data) {
                $city.empty().append('<option value="">Select City</option>');
                $.each(data, function (i, item) {
                    $city.append($('<option>', { value: item.value, text: item.text }));
                });
                $city.prop("disabled", false);
            })
            .fail(function () {
                $city.html('<option value="">Error loading cities</option>');
            })
            .always(function () {
                $loader.addClass("d-none");
            });
    });

    // City -> Barangay
    $("#CityCode").change(function () {
        var cityCode = $(this).val();
        var $barangay = $("#BarangayCode");
        var $loader = $("#barangayLoader");

        if (!cityCode) {
            $barangay.html('<option value="">Select City first</option>').prop("disabled", true);
            return;
        }

        $loader.removeClass("d-none");
        $barangay.prop("disabled", true);

        $.getJSON("/Register/GetBarangays", { cityCode: cityCode })
            .done(function (data) {
                $barangay.empty().append('<option value="">Select Barangay</option>');
                $.each(data, function (i, item) {
                    $barangay.append($('<option>', { value: item.value, text: item.text }));
                });
                $barangay.prop("disabled", false);
            })
            .fail(function () {
                $barangay.html('<option value="">Error loading barangays</option>');
            })
            .always(function () {
                $loader.addClass("d-none");
            });
    });

});
