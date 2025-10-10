document.addEventListener("DOMContentLoaded", () => {
    // ---------------- Global variables ----------------
    const supplierList = document.getElementById("supplierList");
    const supplierPagination = document.getElementById("supplierPagination");
    const supplierSearch = document.getElementById("supplierSearch");
    const suppliersPerPage = 10;

    let selectedSupplier = null;
    window.selectedSupplier = selectedSupplier;
    window.storeId = document.getElementById("StoreId")?.value || "";

    // ---------------- Supplier Search & Pagination ----------------
    if (supplierList && supplierPagination) {
        const allSuppliers = Array.from(supplierList.querySelectorAll(".supplier-item"));
        let filteredSuppliers = [...allSuppliers];
        const currentSupplierPage = { value: 1 };

        // Search function
        function filterSuppliers(searchTerm) {
            const term = searchTerm.toLowerCase().trim();

            if (!term) {
                filteredSuppliers = [...allSuppliers];
            } else {
                filteredSuppliers = allSuppliers.filter(supplier => {
                    const name = (supplier.dataset.name || '').toLowerCase();
                    const email = (supplier.dataset.email || '').toLowerCase();
                    const contact = (supplier.dataset.contact || '').toLowerCase();
                    const type = (supplier.dataset.type || '').toLowerCase();
                    const address = (supplier.dataset.address || '').toLowerCase();

                    return name.includes(term) ||
                        email.includes(term) ||
                        contact.includes(term) ||
                        type.includes(term) ||
                        address.includes(term);
                });
            }

            // Reset to first page when searching
            currentSupplierPage.value = 1;
            renderSupplierPage(1);

            // Show "no results" message if needed
            if (filteredSuppliers.length === 0 && term) {
                supplierList.innerHTML = `
                    <div class="list-group-item text-center py-4">
                        <div class="text-muted">
                            <i class="fas fa-search mb-2" style="font-size: 2rem; opacity: 0.3;"></i>
                            <div>No suppliers found matching "${searchTerm}"</div>
                            <small>Try searching with different keywords</small>
                        </div>
                    </div>
                `;
                supplierPagination.innerHTML = '';

                // Clear supplier details
                clearSupplierDetails();
            }
        }

        // Clear supplier details when no results
        function clearSupplierDetails() {
            $("#supplierName").text("No supplier");
            $("#supplierContact").text("N/A");
            $("#supplierAddress").text("N/A");
            $("#supplierOpenPOs").text("0");
            $("#supplierBalance").text("₱ 0.00");
            $("#supplierPOs").html('<tr><td colspan="4" class="text-center">No recent purchase orders</td></tr>');
            $("#SupplierId").val("");
            $("#SupplierNameInput").val("");
            selectedSupplier = null;
            window.selectedSupplier = null;
        }

        // Search event listeners
        if (supplierSearch) {
            // Real-time search as user types
            supplierSearch.addEventListener("input", (e) => {
                filterSuppliers(e.target.value);
            });

            // Handle search on Enter key
            supplierSearch.addEventListener("keydown", (e) => {
                if (e.key === "Enter") {
                    e.preventDefault();
                    filterSuppliers(e.target.value);
                }
            });

            // Clear search functionality
            supplierSearch.addEventListener("search", (e) => {
                // This event fires when the user clears the search input (X button)
                if (e.target.value === "") {
                    filterSuppliers("");
                }
            });
        }

        function updateSupplierCard(el) {
            const $el = $(el);
            const name = $el.data("name") || "No supplier";
            const email = $el.data("email") || "";
            const contact = $el.data("contact") || "";
            const address = $el.data("address") || "N/A";
            const openPOs = $el.data("openpos") ?? 0;
            const balance = $el.data("balance") ?? 0;
            const recentPOs = $el.data("recentpos") || [];

            $("#supplierName").text(name);
            $("#supplierContact").text(email + (email && contact ? " • " : "") + contact);
            $("#supplierAddress").text(address);
            $("#supplierOpenPOs").text(openPOs);
            $("#supplierBalance").text("₱ " + parseFloat(balance).toFixed(2));

            const tbody = $("#supplierPOs").empty();

            if (recentPOs.length) {
                recentPOs
                    .sort((a, b) => new Date(b.date) - new Date(a.date))
                    .slice(0, 3)
                    .forEach(po => {
                        // Determine status badge class
                        const statusClass =
                            po.status === "Received"
                                ? "bg-success-subtle text-success rounded-pill px-2"
                                : po.status === "Pending"
                                    ? "bg-warning-subtle text-dark rounded-pill px-2"
                                    : po.status === "Cancelled"
                                        ? "bg-danger-subtle text-danger rounded-pill px-2"
                                        : "bg-secondary-subtle text-dark rounded-pill px-2";

                        // Format date as MM-DD-YYYY
                        const poDate = new Date(po.date);
                        const formattedDate = isNaN(poDate)
                            ? "-"
                            : `${String(poDate.getMonth() + 1).padStart(2, '0')}-${String(poDate.getDate()).padStart(2, '0')}-${poDate.getFullYear()}`;

                        // Format total safely
                        const totalAmount = !isNaN(po.total) ? parseFloat(po.total).toFixed(2) : "0.00";

                        tbody.append(`
                <tr>
                    <td><strong>#PO-${po.id}</strong></td>
                    <td>${formattedDate}</td>
                    <td><span class="badge ${statusClass}" style="font-size:0.875rem;">${po.status}</span></td>
                    <td class="text-end"><strong>₱ ${totalAmount}</strong></td>
                </tr>
            `);
                    });
            } else {
                tbody.append('<tr><td colspan="4" class="text-center">No recent Purchase Orders</td></tr>');
            }
        }

        function renderSupplierPage(page) {
            currentSupplierPage.value = page;
            supplierList.innerHTML = "";

            const start = (page - 1) * suppliersPerPage;
            const end = start + suppliersPerPage;
            const pageSuppliers = filteredSuppliers.slice(start, end);

            pageSuppliers.forEach(s => supplierList.appendChild(s));

            // Maintain active selection
            if (selectedSupplier && pageSuppliers.includes(selectedSupplier)) {
                pageSuppliers.forEach(s => s.classList.remove("active"));
                selectedSupplier.classList.add("active");
                updateSupplierCard(selectedSupplier);
                $("#SupplierId").val(selectedSupplier.dataset.id);
                $("#SupplierNameInput").val(selectedSupplier.dataset.name);
            } else if (!selectedSupplier && pageSuppliers.length) {
                selectedSupplier = pageSuppliers[0];
                selectedSupplier.classList.add("active");
                updateSupplierCard(selectedSupplier);
                $("#SupplierId").val(selectedSupplier.dataset.id);
                $("#SupplierNameInput").val(selectedSupplier.dataset.name);
            } else if (pageSuppliers.length === 0) {
                // No suppliers to display, clear details
                clearSupplierDetails();
            }

            renderPagination(
                supplierPagination,
                Math.ceil(filteredSuppliers.length / suppliersPerPage),
                currentSupplierPage,
                renderSupplierPage
            );
        }

        // Supplier click handler
        supplierList.addEventListener("click", e => {
            const item = e.target.closest(".supplier-item");
            if (!item) return;

            // Only handle clicks on actual supplier items, not the "no results" message
            if (!item.classList.contains("supplier-item")) return;

            filteredSuppliers.forEach(s => s.classList.remove("active"));
            item.classList.add("active");
            updateSupplierCard(item);

            $("#SupplierId").val(item.dataset.id);
            $("#SupplierNameInput").val(item.dataset.name);

            selectedSupplier = item;
            window.selectedSupplier = item;
        });

        // Initialize first page
        if (allSuppliers.length) renderSupplierPage(1);
    }

    // ---------------- Pagination ----------------
    function renderPagination(container, totalPages, stateVar, renderPageFunc) {
        container.innerHTML = "";

        if (totalPages <= 1) return; // Don't show pagination for single page

        const createPageItem = (text, page, disabled = false, active = false) => {
            const li = document.createElement("li");
            li.className = `page-item ${disabled ? "disabled" : ""} ${active ? "active" : ""}`;
            li.innerHTML = `<a class="page-link" href="#">${text}</a>`;
            if (!disabled) li.addEventListener("click", e => { e.preventDefault(); renderPageFunc(page); });
            return li;
        };

        container.appendChild(createPageItem("Prev", stateVar.value - 1, stateVar.value === 1));
        for (let i = 1; i <= totalPages; i++) {
            container.appendChild(createPageItem(i, i, false, i === stateVar.value));
        }
        container.appendChild(createPageItem("Next", stateVar.value + 1, stateVar.value === totalPages));
    }

    // ---------------- PO Form Validation ----------------
    const addPOForm = document.getElementById("addPOForm");
    if (addPOForm) {
        addPOForm.addEventListener("submit", e => {
            if (!selectedSupplier) {
                alert("Please select a supplier first.");
                e.preventDefault();
                return;
            }

            const supplierInput = document.getElementById("SupplierId");
            const storeInput = document.getElementById("StoreId");

            supplierInput.value = selectedSupplier.dataset.id;
            storeInput.value = window.storeId;

            const productName = document.querySelector('input[name="NewPO.ProductName"]').value.trim();
            const unitPrice = parseFloat(document.querySelector('input[name="NewPO.UnitPrice"]').value);
            const quantity = parseInt(document.querySelector('input[name="NewPO.Quantity"]').value);

            if (!productName || isNaN(unitPrice) || unitPrice <= 0 || isNaN(quantity) || quantity < 1) {
                alert("Please fill out Product Name, Unit Price (>0), and Quantity (>0).");
                e.preventDefault();
                return;
            }
        });
    }

    // ---------------- Populate PO modal on show ----------------
    const addPOModal = document.getElementById("addPOModal");
    if (addPOModal) {
        addPOModal.addEventListener("show.bs.modal", () => {
            if (selectedSupplier) {
                document.getElementById("SupplierId").value = selectedSupplier.dataset.id;
                document.getElementById("SupplierNameInput").value = selectedSupplier.dataset.name;
            } else {
                document.getElementById("SupplierId").value = "";
                document.getElementById("SupplierNameInput").value = "";
            }

            const storeIdInput = document.getElementById("StoreId");
            if (storeIdInput) storeIdInput.value = window.storeId;
        });
    }

    // ---------------- Dependent Dropdowns ----------------
    const loadDropdown = (loaderId, dropdownId, url, placeholder, dependentDropdowns = []) => {
        const loader = document.querySelector(loaderId);
        const dropdown = document.querySelector(dropdownId);

        dropdown.disabled = true;
        dropdown.innerHTML = `<option value="">${placeholder}</option>`;
        dependentDropdowns.forEach(id => {
            const dep = document.querySelector(id);
            if (dep) {
                dep.disabled = true;
                dep.innerHTML = `<option value="">Select parent first</option>`;
            }
        });
        if (loader) loader.classList.remove("d-none");

        fetch(url)
            .then(res => res.json())
            .then(data => {
                data.forEach(item => {
                    const opt = document.createElement("option");
                    opt.value = item.value;
                    opt.textContent = item.text;
                    dropdown.appendChild(opt);
                });
                dropdown.disabled = false;
            })
            .catch(() => alert("Failed to load data. Please try again."))
            .finally(() => { if (loader) loader.classList.add("d-none"); });
    };

    ["RegionCode", "ProvinceCode", "CityCode"].forEach(id => {
        document.getElementById(id)?.addEventListener("change", function () {
            const region = document.querySelector("#RegionCode")?.value;
            const province = document.querySelector("#ProvinceCode")?.value;
            const city = document.querySelector("#CityCode")?.value;

            if (id === "RegionCode" && region) {
                loadDropdown("#provinceLoader", "#ProvinceCode", `/Suppliers/GetProvinces?regionCode=${region}`, "Select Province", ["#CityCode", "#BarangayCode"]);
            }
            if (id === "ProvinceCode" && province) {
                loadDropdown("#cityLoader", "#CityCode", `/Suppliers/GetCities?provinceCode=${province}`, "Select City / Municipality", ["#BarangayCode"]);
            }
            if (id === "CityCode" && city) {
                loadDropdown("#barangayLoader", "#BarangayCode", `/Suppliers/GetBarangays?cityCode=${city}`, "Select Barangay");
            }
        });
    });
});