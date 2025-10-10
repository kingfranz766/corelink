document.addEventListener('DOMContentLoaded', function () {
    console.log('Finance.js loaded');
    console.log('Selected Range:', selectedRange);
    console.log('Revenue Expense Data:', revenueExpenseData);
    console.log('Expense Breakdown Data:', expenseBreakdownData);

    // Check if Chart.js is available
    if (typeof Chart === 'undefined') {
        console.error('Chart.js is not loaded!');
        return;
    }

    const cssVar = (name, fallback) => {
        const value = getComputedStyle(document.documentElement).getPropertyValue(name).trim();
        return value || fallback;
    };

    const defaultColors = [
        cssVar('--cl-blue', '#2a7fff'),
        cssVar('--cl-green', '#2f7d5a'),
        cssVar('--cl-orange', '#f5b546'),
        cssVar('--cl-red', '#e74c3c'),
        cssVar('--cl-purple', '#9b59b6')
    ];

    // --- Revenue vs Expenses Line Chart ---
    const revenueExpenseEl = document.getElementById('revenueExpenseChart');
    if (revenueExpenseEl) {
        console.log('Found revenue expense chart element');
        console.log('Revenue Expense Data:', revenueExpenseData);

        // Validate data structure
        if (revenueExpenseData && Array.isArray(revenueExpenseData) && revenueExpenseData.length > 0) {
            console.log('First data point:', revenueExpenseData[0]);
            // FIXED: Use lowercase property names as serialized by ASP.NET Core
            console.log('Labels:', revenueExpenseData.map(p => p.period));
            console.log('Revenue values:', revenueExpenseData.map(p => p.revenue));
            console.log('Expense values:', revenueExpenseData.map(p => p.expenses));

            try {
                // FIXED: Use lowercase property names
                const revenueValues = revenueExpenseData.map(p => Number(p.revenue) || 0);
                const expenseValues = revenueExpenseData.map(p => Number(p.expenses) || 0);

                // Configure chart based on selected range
                const chartConfig = getChartConfig(selectedRange);

                new Chart(revenueExpenseEl, {
                    type: 'line',
                    data: {
                        labels: revenueExpenseData.map(p => p.period), // FIXED: lowercase
                        datasets: [
                            {
                                label: 'Sales',
                                data: revenueValues,
                                borderColor: defaultColors[0],
                                backgroundColor: 'rgba(42,127,255,.1)',
                                fill: true,
                                tension: 0.3,
                                pointRadius: 4,
                                pointBackgroundColor: defaultColors[0]
                            },
                            {
                                label: 'Expenses',
                                data: expenseValues,
                                borderColor: defaultColors[2],
                                backgroundColor: 'rgba(245,181,70,.1)',
                                fill: true,
                                tension: 0.3,
                                pointRadius: 4,
                                pointBackgroundColor: defaultColors[2]
                            }
                        ]
                    },
                    options: {
                        responsive: true,
                        maintainAspectRatio: false,
                        plugins: {
                            legend: {
                                display: true,
                                position: 'top'
                            },
                            tooltip: {
                                mode: 'index',
                                intersect: false,
                                callbacks: {
                                    label: function (context) {
                                        return context.dataset.label + ': ₱ ' + context.parsed.y.toLocaleString('en-PH');
                                    }
                                }
                            }
                        },
                        scales: {
                            x: {
                                grid: { display: false },
                                ticks: {
                                    maxRotation: chartConfig.maxRotation,
                                    minRotation: chartConfig.minRotation
                                }
                            },
                            y: {
                                beginAtZero: true,
                                ticks: {
                                    callback: function (value) {
                                        return '₱ ' + value.toLocaleString('en-PH');
                                    }
                                }
                            }
                        },
                        interaction: {
                            mode: 'nearest',
                            axis: 'x',
                            intersect: false
                        }
                    }
                });
                console.log('Revenue expense chart created successfully');
            } catch (error) {
                console.error('Error creating revenue expense chart:', error);
                // Display error message
                revenueExpenseEl.innerHTML = '<div class="text-center p-3 text-danger">Error creating chart: ' + error.message + '</div>';
            }
        } else {
            console.warn('No revenue expense data available or invalid data format');
            revenueExpenseEl.innerHTML = '<div class="text-center p-3 text-muted">No chart data available for this period</div>';
        }
    }

    // Get chart configuration based on selected range
    function getChartConfig(range) {
        switch (range) {
            case 'month':
                return {
                    maxRotation: 45,
                    minRotation: 0
                };
            case 'quarter':
                return {
                    maxRotation: 0,
                    minRotation: 0
                };
            case 'year':
                return {
                    maxRotation: 45,
                    minRotation: 0
                };
            default:
                return {
                    maxRotation: 45,
                    minRotation: 0
                };
        }
    }

    // --- Expense Breakdown Donut Chart ---
    const expEl = document.getElementById('expenseChart');
    if (expEl) {
        console.log('Found expense chart element');

        if (expenseBreakdownData && expenseBreakdownData.length > 0) {
            try {
                // FIXED: Use lowercase property names
                const amounts = expenseBreakdownData.map(e => Number(e.amount) || 0);
                const total = amounts.reduce((sum, val) => sum + val, 0);

                // Only create chart if there's data
                if (total > 0) {
                    const colors = expenseBreakdownData.map((_, i) => defaultColors[i % defaultColors.length]);

                    const expenseChart = new Chart(expEl, {
                        type: 'doughnut',
                        data: {
                            labels: expenseBreakdownData.map(e => e.category), // FIXED: lowercase
                            datasets: [{
                                data: amounts,
                                backgroundColor: colors,
                                borderWidth: 2,
                                borderColor: '#fff'
                            }]
                        },
                        options: {
                            responsive: true,
                            maintainAspectRatio: false,
                            plugins: {
                                legend: { display: false },
                                tooltip: {
                                    callbacks: {
                                        label: function (context) {
                                            const label = context.label || '';
                                            const value = context.parsed || 0;
                                            const percentage = ((value / total) * 100).toFixed(1);
                                            return `${label}: ₱${value.toLocaleString('en-PH')} (${percentage}%)`;
                                        }
                                    }
                                }
                            },
                            cutout: '65%',
                            animation: {
                                animateScale: true,
                                animateRotate: true
                            }
                        }
                    });

                    // Add center text
                    addCenterText(total);
                    console.log('Expense chart created successfully');
                } else {
                    expEl.innerHTML = '<div class="text-center p-3 text-muted">No expense data available for this period</div>';
                }
            } catch (error) {
                console.error('Error creating expense chart:', error);
                expEl.innerHTML = '<div class="text-center p-3 text-danger">Error creating expense chart: ' + error.message + '</div>';
            }
        } else {
            console.warn('No expense breakdown data available');
            expEl.innerHTML = '<div class="text-center p-3 text-muted">No expense data available for this period</div>';
        }
    }

    function addCenterText(total) {
        const container = document.getElementById('expenseDonutContainer');
        if (!container) return;

        // Remove existing center text
        const existingText = container.querySelector('.chart-center-text');
        if (existingText) existingText.remove();

        const centerText = document.createElement('div');
        centerText.className = 'chart-center-text';
        centerText.style.position = 'absolute';
        centerText.style.top = '50%';
        centerText.style.left = '50%';
        centerText.style.transform = 'translate(-50%, -50%)';
        centerText.style.textAlign = 'center';
        centerText.style.pointerEvents = 'none';
        centerText.innerHTML = `
            <div style="font-size:1.3rem;font-weight:700;color:#212529;">₱ ${total.toLocaleString('en-PH')}</div>
            <div style="font-size:0.8rem;color:#6c757d;">Total</div>
        `;

        container.appendChild(centerText);
    }

    // --- EVAT/Tax Toggle ---
    const showEVATBtn = document.getElementById('showEVAT');
    const showTaxBtn = document.getElementById('showTax');
    const evatSection = document.getElementById('evatSection');
    const taxSection = document.getElementById('taxSection');

    if (showEVATBtn && showTaxBtn && evatSection && taxSection) {
        showEVATBtn.addEventListener('click', () => {
            showEVATBtn.classList.add('active');
            showTaxBtn.classList.remove('active');
            evatSection.style.display = 'block';
            taxSection.style.display = 'none';
        });

        showTaxBtn.addEventListener('click', () => {
            showTaxBtn.classList.add('active');
            showEVATBtn.classList.remove('active');
            taxSection.style.display = 'block';
            evatSection.style.display = 'none';
        });
    }

    // --- EVAT Monthly/Yearly Toggle ---
    const monthlyEVATBtn = document.getElementById('monthlyEVAT');
    const yearlyEVATBtn = document.getElementById('yearlyEVAT');
    const monthlyEVATHistory = document.getElementById('monthlyEVATHistory');
    const yearlyEVATHistory = document.getElementById('yearlyEVATHistory');

    if (monthlyEVATBtn && yearlyEVATBtn && monthlyEVATHistory && yearlyEVATHistory) {
        monthlyEVATBtn.addEventListener('click', function () {
            monthlyEVATBtn.classList.add('active');
            yearlyEVATBtn.classList.remove('active');
            monthlyEVATHistory.style.display = 'block';
            yearlyEVATHistory.style.display = 'none';
        });

        yearlyEVATBtn.addEventListener('click', function () {
            yearlyEVATBtn.classList.add('active');
            monthlyEVATBtn.classList.remove('active');
            yearlyEVATHistory.style.display = 'block';
            monthlyEVATHistory.style.display = 'none';
        });
    }

    // --- Tax Monthly/Yearly Toggle ---
    const monthlyTaxBtn = document.getElementById('monthlyTax');
    const yearlyTaxBtn = document.getElementById('yearlyTax');
    const monthlyTaxHistory = document.getElementById('monthlyTaxHistory');
    const yearlyTaxHistory = document.getElementById('yearlyTaxHistory');

    if (monthlyTaxBtn && yearlyTaxBtn && monthlyTaxHistory && yearlyTaxHistory) {
        monthlyTaxBtn.addEventListener('click', function () {
            monthlyTaxBtn.classList.add('active');
            yearlyTaxBtn.classList.remove('active');
            monthlyTaxHistory.style.display = 'block';
            yearlyTaxHistory.style.display = 'none';
        });

        yearlyTaxBtn.addEventListener('click', function () {
            yearlyTaxBtn.classList.add('active');
            monthlyTaxBtn.classList.remove('active');
            yearlyTaxHistory.style.display = 'block';
            monthlyTaxHistory.style.display = 'none';
        });
    }

    const rangeSelect = document.querySelector('select[name="range"]');
    if (rangeSelect) {
        rangeSelect.addEventListener('change', function () {
            console.log('Range changed to:', this.value);
        });
    }
});