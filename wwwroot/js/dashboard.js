document.addEventListener('DOMContentLoaded', () => {
    const cssVar = (name) => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
    const blue = cssVar('--cl-blue') || '#4C8BF5';
    const green = cssVar('--cl-green') || '#2F7D5A';

    let paymentChart;
    let salesChart;

    function initializeCharts() {
        const paymentCtx = document.getElementById('paymentChart');
        if (paymentCtx && window.Chart) {
            paymentChart = new Chart(paymentCtx, {
                type: 'doughnut',
                data: {
                    labels: ['Cash', 'Digital'],
                    datasets: [{
                        data: [0, 0],
                        backgroundColor: [green, blue],
                        borderWidth: 0
                    }]
                },
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    cutout: '70%',
                    plugins: {
                        legend: { display: false },
                        tooltip: { enabled: true }
                    }
                }
            });
        }

        const salesCtx = document.getElementById('salesChart');
        if (salesCtx && window.Chart) {
            salesChart = new Chart(salesCtx, {
                type: 'line',
                data: {
                    labels: [],
                    datasets: [
                        {
                            label: 'Cash',
                            data: [],
                            borderColor: green,
                            backgroundColor: green + '33',
                            tension: 0.3,
                            fill: true
                        },
                        {
                            label: 'Digital',
                            data: [],
                            borderColor: blue,
                            backgroundColor: blue + '33',
                            tension: 0.3,
                            fill: true
                        }
                    ]
                },
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    scales: {
                        x: {
                            title: { display: true, text: 'Date' },
                            grid: { display: false }
                        },
                        y: {
                            beginAtZero: true,
                            title: { display: true, text: '₱ Sales' },
                            grid: { color: 'rgba(0,0,0,0.1)' }
                        }
                    },
                    plugins: {
                        legend: { display: false },
                        tooltip: {
                            mode: 'index',
                            intersect: false
                        }
                    }
                }
            });
        }
    }

    window.updateSalesChart = function (periodKey) {
        const dataKey = dashboardData[periodKey] ? periodKey : Object.keys(dashboardData)[0];
        const salesData = dashboardData[dataKey]?.salesByDate || [];

        if (!salesChart) {
            return;
        }

        if (!salesData || salesData.length === 0) {
            salesChart.data.labels = [];
            salesChart.data.datasets[0].data = [];
            salesChart.data.datasets[1].data = [];
            salesChart.update();
            return;
        }

        const labels = salesData.map(d => d.dateLabel || d.DateLabel || '');
        const cash = salesData.map(d => d.cash || d.Cash || 0);
        const digital = salesData.map(d => d.digital || d.Digital || 0);

        salesChart.data.labels = labels;
        salesChart.data.datasets[0].data = cash;
        salesChart.data.datasets[1].data = digital;

        salesChart.update();
    };

    function addCenterText(container, text, subtitle) {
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
        centerText.innerHTML = `<div style="font-size: 1.3rem; font-weight: 700; color: #212529;">${text}</div><div style="font-size: 0.8rem; color: #6c757d;">${subtitle || ''}</div>`;

        container.style.position = 'relative';
        container.appendChild(centerText);
    }

    window.updatePaymentChart = function (periodKey) {
        const dataKey = dashboardData[periodKey] ? periodKey : Object.keys(dashboardData)[0];

        if (!dashboardData[dataKey] || !paymentChart) {
            return;
        }

        const data = dashboardData[dataKey];
        const payments = data.paymentTypes || [0, 0];
        const total = payments.reduce((a, b) => a + b, 0);

        paymentChart.data.datasets[0].data = payments;
        paymentChart.update();

        addCenterText(paymentChart.canvas.parentElement, '₱ ' + total.toLocaleString(), 'Total');

        const cashPct = total > 0 ? Math.round((payments[0] / total) * 100) : 0;
        const digitalPct = total > 0 ? Math.round((payments[1] / total) * 100) : 0;

        const cashLegend = document.querySelector('li:has(#legend-cash)');
        const digitalLegend = document.querySelector('li:has(#legend-digital)');

        if (cashLegend) {
            const span = cashLegend.querySelector('span');
            cashLegend.innerHTML = '';
            cashLegend.appendChild(span);
            cashLegend.appendChild(document.createTextNode(` Cash (${cashPct}%)`));
        }

        if (digitalLegend) {
            const span = digitalLegend.querySelector('span');
            digitalLegend.innerHTML = '';
            digitalLegend.appendChild(span);
            digitalLegend.appendChild(document.createTextNode(` Digital (${digitalPct}%)`));
        }
    };

    initializeCharts();

    const timeFilter = document.getElementById('timeFilter');
    const currentRange = timeFilter ? timeFilter.value : 'this-week';

    setTimeout(() => {
        if (typeof window.updatePaymentChart === 'function') {
            window.updatePaymentChart(currentRange);
        }
        if (typeof window.updateSalesChart === 'function') {
            window.updateSalesChart(currentRange);
        }
    }, 100);
});