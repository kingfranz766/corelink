document.addEventListener('DOMContentLoaded', () => {
    const tableBody = document.getElementById("invBody");
    const allRows = Array.from(tableBody.querySelectorAll("tr"));
    const pagination = document.querySelector(".pagination");
    const invCount = document.getElementById("invCount");

    const searchInput = document.getElementById("invSearch");
    const categorySelect = document.getElementById("invCategory");
    const brandSelect = document.getElementById("invBrand");
    const resetBtn = document.getElementById("invReset");
    const archivedBtn = document.querySelector(".btn-archived");

    // Add product modal selects for inline "Other"
    const productCategorySelect = document.getElementById('productCategorySelect');
    const productBrandSelect = document.getElementById('productBrandSelect');
    const newCategoryInput = document.getElementById('newCategoryInput');
    const newBrandInput = document.getElementById('newBrandInput');

    const rowsPerPage = 10;
    let currentPage = 1;
    let showingArchived = false;

    // Mark rows as archived
    allRows.forEach(row => {
        const isArchived = row.querySelector(".btn-toggle-archive")?.getAttribute("data-archived") === "true";
        row.setAttribute("data-archived", isArchived);
    });

    // Toggle inline new category/brand inputs
    if (productCategorySelect && newCategoryInput) {
        productCategorySelect.addEventListener('change', () => {
            newCategoryInput.style.display = productCategorySelect.value === 'other' ? 'block' : 'none';
        });
    }

    if (productBrandSelect && newBrandInput) {
        productBrandSelect.addEventListener('change', () => {
            newBrandInput.style.display = productBrandSelect.value === 'other' ? 'block' : 'none';
        });
    }

    // Filtering
    function getFilteredRows() {
        const term = searchInput.value.toLowerCase().trim();
        const category = categorySelect.value || "";
        const brand = brandSelect.value || "";

        return allRows.filter(row => {
            const sku = row.children[0].textContent.toLowerCase();
            const name = row.children[1].textContent.toLowerCase();
            const rowCat = row.getAttribute("data-category-id") || "";
            const rowBrand = row.getAttribute("data-brand-id") || "";
            const isArchived = row.getAttribute("data-archived") === "true";

            const matchesSearch = !term || sku.includes(term) || name.includes(term);
            const matchesCategory = category === "" || rowCat === category;
            const matchesBrand = brand === "" || rowBrand === brand;

            const matchesArchived = showingArchived ? isArchived : !isArchived;

            return matchesSearch && matchesCategory && matchesBrand && matchesArchived;
        });
    }

    // Render table
    function renderTable() {
        const filtered = getFilteredRows();
        const total = filtered.length;
        const totalPages = Math.max(1, Math.ceil(total / rowsPerPage));

        if (currentPage > totalPages) currentPage = totalPages;

        const start = (currentPage - 1) * rowsPerPage;
        const end = start + rowsPerPage;
        const visible = filtered.slice(start, end);

        tableBody.innerHTML = "";
        if (visible.length > 0) {
            visible.forEach(r => tableBody.appendChild(r));
        } else {
            const tr = document.createElement("tr");
            const td = document.createElement("td");
            td.colSpan = 8;
            td.className = "text-center text-muted";
            td.textContent = "No items found";
            tr.appendChild(td);
            tableBody.appendChild(tr);
        }

        invCount.textContent = total > 0
            ? `Showing ${start + 1} - ${Math.min(end, total)} of ${total}`
            : "Showing 0 of 0";

        // Pagination
        pagination.innerHTML = "";
        if (totalPages > 1) {
            const prev = document.createElement("li");
            prev.className = "page-item " + (currentPage === 1 ? "disabled" : "");
            prev.innerHTML = `<a class="page-link" href="#">Prev</a>`;
            prev.onclick = e => { e.preventDefault(); if (currentPage > 1) { currentPage--; renderTable(); } };
            pagination.appendChild(prev);

            for (let i = 1; i <= totalPages; i++) {
                const li = document.createElement("li");
                li.className = "page-item " + (i === currentPage ? "active" : "");
                li.innerHTML = `<a class="page-link" href="#">${i}</a>`;
                li.onclick = e => { e.preventDefault(); currentPage = i; renderTable(); };
                pagination.appendChild(li);
            }

            const next = document.createElement("li");
            next.className = "page-item " + (currentPage === totalPages ? "disabled" : "");
            next.innerHTML = `<a class="page-link" href="#">Next</a>`;
            next.onclick = e => { e.preventDefault(); if (currentPage < totalPages) { currentPage++; renderTable(); } };
            pagination.appendChild(next);
        }
    }

    // Filter event listeners
    searchInput.addEventListener("input", () => { currentPage = 1; renderTable(); });
    categorySelect.addEventListener("change", () => { currentPage = 1; renderTable(); });
    brandSelect.addEventListener("change", () => { currentPage = 1; renderTable(); });
    resetBtn.addEventListener("click", e => {
        e.preventDefault();
        searchInput.value = "";
        categorySelect.value = "";
        brandSelect.value = "";
        showingArchived = false;
        archivedBtn.innerHTML = '<i class="fas fa-box-archive"></i> Show Archived';
        const banner = document.getElementById("archivedBanner");
        if (banner) banner.style.display = "none";
        currentPage = 1;
        renderTable();
    });

    // Archived toggle
    archivedBtn.addEventListener("click", () => {
        showingArchived = !showingArchived;
        archivedBtn.innerHTML = showingArchived
            ? '<i class="fas fa-box-open"></i> Show Active'
            : '<i class="fas fa-box-archive"></i> Show Archived';
        currentPage = 1;
        const banner = document.getElementById("archivedBanner");
        if (banner) banner.style.display = showingArchived ? "block" : "none";
        renderTable();
    });

    // Initial render
    renderTable();

    // Sorting
    document.querySelectorAll("th.sortable").forEach(header => {
        header.addEventListener("click", () => {
            const table = header.closest("table");
            const tbody = table.querySelector("tbody");
            const rows = Array.from(tbody.querySelectorAll("tr"));
            const index = Array.from(header.parentNode.children).indexOf(header);
            const ascending = !header.classList.contains("asc");

            rows.sort((a, b) => {
                const cellA = a.children[index].innerText.trim().toLowerCase();
                const cellB = b.children[index].innerText.trim().toLowerCase();
                return ascending ? cellA.localeCompare(cellB) : cellB.localeCompare(cellA);
            });

            rows.forEach(row => tbody.appendChild(row));
            table.querySelectorAll("th").forEach(th => th.classList.remove("asc", "desc"));
            header.classList.add(ascending ? "asc" : "desc");
        });
    });

    // Edit modal population
    $(document).on("click", ".btn-edit-product", function () {
        const btn = $(this);
        $("#editItemModal input[name='Id']").val(btn.data("id"));
        $("#editItemModal input[name='StoreId']").val(btn.data("store"));
        $("#editItemModal input[name='Name']").val(btn.data("name"));
        $("#editItemModal input[name='Sku']").val(btn.data("sku"));
        $("#editItemModal input[name='CostPrice']").val(btn.data("cost"));
        $("#editItemModal input[name='SellingPrice']").val(btn.data("selling"));
        $("#editItemModal input[name='QuantityOnHand']").val(btn.data("qty"));
        $("#editItemModal select[name='CategoryId']").val(btn.data("category"));
        $("#editItemModal select[name='BrandId']").val(btn.data("brand"));
    });

    // Archive toggle modal
    document.addEventListener("click", e => {
        const toggleBtn = e.target.closest && e.target.closest(".btn-toggle-archive");
        if (!toggleBtn) return;

        const id = toggleBtn.getAttribute("data-id");
        const archivedAttr = (toggleBtn.getAttribute("data-archived") || "").toLowerCase();
        const isArchived = archivedAttr === "true";

        const archiveProductId = document.getElementById("archiveProductId");
        const archiveAction = document.getElementById("archiveAction");
        if (archiveProductId) archiveProductId.value = id;
        if (archiveAction) archiveAction.value = isArchived ? "unarchive" : "archive";

        const modalText = document.getElementById("archiveModalText");
        const confirmBtn = document.getElementById("confirmDeleteBtn");
        const modalTitle = document.getElementById("archiveModalTitle");

        if (modalTitle) modalTitle.textContent = isArchived ? "Unarchive Item" : "Archive Item";
        if (modalText) modalText.textContent = isArchived
            ? "Do you want to unarchive this product?"
            : "Do you want to archive this product?";

        if (confirmBtn) {
            confirmBtn.textContent = isArchived ? "Unarchive" : "Archive";
            confirmBtn.className = isArchived ? "btn btn-success" : "btn btn-warning";
        }
    });
});
