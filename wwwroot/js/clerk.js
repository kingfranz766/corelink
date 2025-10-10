document.addEventListener("DOMContentLoaded", () => {

    // ---------------- Global Data ----------------
    const users = window.clerkData?.users || [];
    const clerkList = document.getElementById("clerkList");
    const clerkSearch = document.getElementById("clerkSearch");

    let filteredClerks = [...users];
    let selectedClerk = null;

    // ---------------- Render Clerk List ----------------
    function renderClerkList() {
        clerkList.innerHTML = "";

        if (filteredClerks.length === 0) {
            clerkList.classList.remove("has-items");
            clerkList.classList.add("empty");

            clerkList.innerHTML = `
                <div class="text-center text-muted py-4">
                    <strong>No Clerks Found.</strong><br />
                    Let’s add your first clerk to get started!
                </div>
            `;
            clearClerkDetails();
            return;
        }

        clerkList.classList.add("has-items");
        clerkList.classList.remove("empty");

        filteredClerks.forEach(clerk => {
            const item = document.createElement("a");
            item.href = "#";
            item.className = "list-group-item list-group-item-action d-flex align-items-center justify-content-between clerk-item";

            const lastLoginDisplay = clerk.LastLoginAt
                ? new Date(clerk.LastLoginAt).toLocaleDateString("en-US", { month: "short", day: "2-digit" })
                : "-";

            item.innerHTML = `
                <div>
                    <div class="fw-semibold">${clerk.Firstname || ""} ${clerk.Lastname || ""}</div>
                    <div class="text-muted small">${clerk.Contact || "No contact"}</div>
                </div>
                <span class="text-muted small">${lastLoginDisplay}</span>
            `;

            item.addEventListener("click", e => {
                e.preventDefault();
                selectClerk(clerk, item);
            });

            clerkList.appendChild(item);

            // Keep selected state if applicable
            if (selectedClerk && selectedClerk.Id === clerk.Id) {
                item.classList.add("active");
            }
        });

        // Auto-select first if none selected
        if (!selectedClerk && filteredClerks.length > 0) {
            const first = clerkList.querySelector(".clerk-item");
            selectClerk(filteredClerks[0], first);
        }
    }

    // ---------------- Select Clerk ----------------
    function selectClerk(clerk, element) {
        // Deselect others
        document.querySelectorAll(".clerk-item").forEach(el => el.classList.remove("active"));
        // Highlight current
        if (element) element.classList.add("active");

        selectedClerk = clerk;

        // Update details
        document.getElementById("clerkName").textContent = `${clerk.Firstname || ""} ${clerk.Lastname || ""}`.trim() || "Unknown";
        document.getElementById("clerkContact").textContent = clerk.Contact || "N/A";
        document.getElementById("clerkEmail").textContent = clerk.Email || "N/A";
        document.getElementById("clerkRole").textContent = clerk.Role || "-";

        const lastLogin = clerk.LastLoginAt
            ? new Date(clerk.LastLoginAt + (clerk.LastLoginAt.includes("Z") ? "" : "Z")).toLocaleString("en-US", {
                month: "short",
                day: "2-digit",
                year: "numeric",
                hour: "2-digit",
                minute: "2-digit"
            })
            : "-";
        document.getElementById("clerkLastLogin").textContent = lastLogin;

        // TODO: You can later add updateClerkActivity(clerk.Id) here
    }

    // ---------------- Clear Details ----------------
    function clearClerkDetails() {
        document.getElementById("clerkName").textContent = "No clerk selected";
        document.getElementById("clerkContact").textContent = "N/A";
        document.getElementById("clerkEmail").textContent = "N/A";
        document.getElementById("clerkRole").textContent = "-";
        document.getElementById("clerkLastLogin").textContent = "-";
    }

    // ---------------- Search ----------------
    function filterClerks(searchTerm) {
        const term = searchTerm.trim().toLowerCase();
        if (!term) {
            filteredClerks = [...users];
        } else {
            filteredClerks = users.filter(c => {
                const fullName = `${c.Firstname || ""} ${c.Lastname || ""}`.toLowerCase();
                return (
                    fullName.includes(term) ||
                    (c.Email || "").toLowerCase().includes(term) ||
                    (c.Contact || "").toLowerCase().includes(term) ||
                    (c.Role || "").toLowerCase().includes(term)
                );
            });
        }
        selectedClerk = null; // reset selection
        renderClerkList();

        // If no results
        if (filteredClerks.length === 0 && term) {
            clerkList.innerHTML = `
                <div class="list-group-item text-center py-4">
                    <div class="text-muted">
                        <i class="fas fa-search mb-2" style="font-size: 2rem; opacity: 0.3;"></i>
                        <div>No clerks found matching "${searchTerm}"</div>
                        <small>Try searching with different keywords</small>
                    </div>
                </div>
            `;
            clearClerkDetails();
        }
    }

    // ---------------- Search Events ----------------
    if (clerkSearch) {
        clerkSearch.addEventListener("input", e => filterClerks(e.target.value));
        clerkSearch.addEventListener("search", e => filterClerks(e.target.value));
        clerkSearch.addEventListener("keydown", e => {
            if (e.key === "Enter") {
                e.preventDefault();
                filterClerks(e.target.value);
            }
        });
    }

    // ---------------- Init ----------------
    renderClerkList();

});
