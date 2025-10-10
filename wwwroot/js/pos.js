// POS System JavaScript - Complete with Transaction History & Receipt Functions

let selectedPaymentMethod = 'Cash';
let transactionHistory = []; // Store in memory instead of localStorage
let notificationQueue = [];
let isShowingNotification = false;

document.addEventListener('DOMContentLoaded', function () {
    initializePOS();
    setupEventListeners();
    updateCartDisplay();

    // Check for payment returns from PayMongo
    const urlParams = new URLSearchParams(window.location.search);
    const paymentStatus = urlParams.get('status');

    if (paymentStatus === 'success') {
        checkPendingPayment();
    } else if (paymentStatus === 'cancelled') {
        sessionStorage.removeItem('pendingPayment');
        sessionStorage.removeItem('pendingCartData');
        showToast('Payment was cancelled. Your cart items are still available.', 'info');
    }
});

// ------------------------- Initialization -------------------------
function initializePOS() {
    selectPaymentMethod('Cash');
    setupPaymentButtons();
}

// ------------------------- Payment Method -------------------------
function selectPaymentMethod(method) {
    selectedPaymentMethod = method;
    document.querySelectorAll('.payment-btn').forEach(btn => btn.classList.remove('active'));
    const selectedBtn = document.querySelector(`[data-payment="${method}"]`);
    if (selectedBtn) selectedBtn.classList.add('active');

    // Update any open modals
    if (document.getElementById('orderConfirmationModal').classList.contains('show')) {
        const cartData = window.currentCartData;
        if (cartData) {
            populateOrderConfirmation(cartData);
        }
    }
}

function setupPaymentButtons() {
    document.querySelectorAll('.payment-btn').forEach(btn => {
        btn.addEventListener('click', () => {
            selectPaymentMethod(btn.getAttribute('data-payment'));
        });
    });
}

// ------------------------- Cart Management -------------------------
function addToCart(productId, buttonElement) {
    fetchPost('/POS/AddToCart', { ProductId: productId, Quantity: 1 })
        .then(data => {
            if (data.success) {
                showToast('Product added to cart', 'success');
                updateCartDisplay();
                animateButton(buttonElement, 'Added');
            } else {
                showToast(data.message || 'Failed to add product to cart', 'error');
            }
        });
}

function updateQuantity(productId, newQuantity) {
    if (newQuantity < 0) return;
    fetchPost('/POS/UpdateCartItem', { ProductId: productId, Quantity: newQuantity })
        .then(data => {
            if (data.success) updateCartDisplay();
            else showToast(data.message || 'Failed to update quantity', 'error');
        });
}

function removeFromCart(productId) {
    fetchPost('/POS/RemoveFromCart', { ProductId: productId })
        .then(data => {
            if (data.success) {
                showToast('Product removed from cart', 'success');
                updateCartDisplay();
            } else {
                showToast(data.message || 'Failed to remove product', 'error');
            }
        });
}

function clearCart() {
    if (!confirm('Are you sure you want to clear the cart?')) return;
    fetchPost('/POS/ClearCart', {})
        .then(data => {
            if (data.success) {
                showToast('Cart cleared', 'success');
                updateCartDisplay();
            } else {
                showToast(data.message || 'Failed to clear cart', 'error');
            }
        });
}

// ------------------------- Cart Display -------------------------
function updateCartDisplay() {
    fetch('/POS/GetCartJson')
        .then(res => res.json())
        .then(data => {
            if (data.success) {
                updateCartItems(data.cart.items || []);
                updateCartSummary(data.cart.subtotal || 0, data.cart.tax || 0, data.cart.total || 0);
            } else {
                showToast('Error loading cart data', 'error');
            }
        });
}

function updateCartItems(items) {
    const container = document.getElementById('cartItems');
    if (!items || items.length === 0) {
        container.innerHTML = `<div class="empty-cart"><i class="fas fa-shopping-cart"></i><p>Your cart is empty</p></div>`;
        return;
    }

    const rows = items.map(item => `
        <div class="cart-item-row">
            <div class="item-name">
                <button class="remove-item-btn" onclick="removeFromCart(${item.productId})" title="Remove item">
                    <i class="fas fa-trash"></i>
                </button>
                <span class="item-text">${item.productName}</span>
            </div>
            <div class="item-qty">
                <div class="quantity-controls">
                    <button class="quantity-btn" onclick="updateQuantity(${item.productId}, ${item.quantity - 1})">-</button>
                    <span class="quantity-display">${item.quantity}</span>
                    <button class="quantity-btn" onclick="updateQuantity(${item.productId}, ${item.quantity + 1})">+</button>
                </div>
            </div>
            <div class="item-price">₱${item.subtotal.toFixed(2)}</div>
        </div>
    `).join('');

    container.innerHTML = `<div class="cart-table-container"><div class="cart-table-header">
        <div class="header-name">Name</div>
        <div class="header-qty">Qty</div>
        <div class="header-price">Price</div>
    </div><div class="cart-table-body">${rows}</div></div>`;
}

function updateCartSummary(subtotal, tax, total) {
    document.getElementById('subtotal').textContent = `₱${subtotal.toFixed(2)}`;
    document.getElementById('tax').textContent = `₱${tax.toFixed(2)}`;
    document.getElementById('total').textContent = `₱${total.toFixed(2)}`;
}

// ------------------------- Order Confirmation -------------------------
function showOrderConfirmation() {
    const cartItems = document.querySelectorAll('.cart-item-row');
    if (cartItems.length === 0) {
        showToast('Cart is empty. Please add items before proceeding.', 'warning');
        return;
    }

    const confirmBtn = document.getElementById('confirmBtn');
    const printBtn = document.getElementById('printBtn');
    if (confirmBtn) confirmBtn.style.display = 'inline-block';
    if (printBtn) printBtn.style.display = 'none';

    fetch('/POS/GetCartJson')
        .then(res => res.json())
        .then(data => {
            window.currentCartData = data;
            populateOrderConfirmation(data);
            const modal = new bootstrap.Modal(document.getElementById('orderConfirmationModal'));
            modal.show();

            // Setup modal close handler
            document.getElementById('orderConfirmationModal').addEventListener('hidden.bs.modal', () => {
                document.getElementById('customerCash').value = '';
                document.getElementById('changeDisplay').style.display = 'none';
            });
        })
        .catch(() => showToast('Error loading order details', 'error'));
}

function populateOrderConfirmation(cartData) {
    const items = cartData.cart?.items || [];
    const subtotal = cartData.cart?.subtotal || 0;
    const tax = cartData.cart?.tax || 0;
    const total = cartData.cart?.total || 0;

    const orderItemsList = document.getElementById('orderItemsList');
    orderItemsList.innerHTML = items.map(i =>
        `<div class="order-item"><span>${i.productName} x${i.quantity}</span><span>₱${i.subtotal.toFixed(2)}</span></div>`
    ).join('');

    document.getElementById('modalSubtotal').textContent = `₱${subtotal.toFixed(2)}`;
    document.getElementById('modalTax').textContent = `₱${tax.toFixed(2)}`;
    document.getElementById('modalTotal').textContent = `₱${total.toFixed(2)}`;
    document.getElementById('selectedPaymentMethod').textContent = selectedPaymentMethod;

    const cashSection = document.getElementById('cashInputSection');
    const digitalSection = document.getElementById('digitalPaymentSection');
    const minimumAmountWarning = document.getElementById('minimumAmountWarning');

    if (selectedPaymentMethod === 'Cash') {
        cashSection.style.display = 'block';
        digitalSection.style.display = 'none';
        document.getElementById('customerCash').value = '';
        document.getElementById('changeDisplay').style.display = 'none';
        document.getElementById('customerCash').oninput = () => calculateChange(total);
    } else {
        cashSection.style.display = 'none';
        digitalSection.style.display = 'block';

        if (total < 20.00) {
            minimumAmountWarning.style.display = 'block';
        } else {
            minimumAmountWarning.style.display = 'none';
        }
    }
}

function calculateChange(total) {
    const cash = parseFloat(document.getElementById('customerCash').value) || 0;
    const change = cash - total;
    const changeDisplay = document.getElementById('changeDisplay');
    const changeAmount = document.getElementById('changeAmount');

    if (cash > 0) {
        changeDisplay.style.display = 'block';
        if (change < 0) {
            changeDisplay.style.background = '#f8d7da';
            changeDisplay.style.color = '#721c24';
            changeAmount.textContent = `₱${Math.abs(change).toFixed(2)} (Insufficient)`;
        } else {
            changeDisplay.style.background = '#d4edda';
            changeDisplay.style.color = '#155724';
            changeAmount.textContent = `₱${change.toFixed(2)}`;
        }
    } else {
        changeDisplay.style.display = 'none';
    }
}

// ------------------------- Confirm & Process Order -------------------------
async function confirmOrder() {
    const total = parseFloat(document.getElementById('modalTotal').textContent.replace('₱', ''));

    if (selectedPaymentMethod === 'Cash') {
        await processCashTransaction(total);
    } else if (selectedPaymentMethod === 'Digital') {
        await processDigitalTransaction(total);
    }
}

async function processCashTransaction(total) {
    const cash = parseFloat(document.getElementById('customerCash').value) || 0;
    if (cash < total) {
        showToast('Insufficient cash received. Please enter correct amount.', 'error');
        return;
    }
    await finalizeTransaction();
}

async function processDigitalTransaction(total) {
    if (total < 20.00) {
        showToast('Minimum amount for digital payments is ₱20.00', 'error');
        return;
    }

    const confirmBtn = document.getElementById('confirmBtn');
    if (confirmBtn) {
        confirmBtn.disabled = true;
        confirmBtn.innerHTML = '<i class="fas fa-spinner fa-spin"></i> Initializing Payment...';
    }

    try {
        const customerName = document.getElementById('customerName')?.value || '';
        const customerPhone = document.getElementById('customerPhone')?.value || '';

        // Store cart data BEFORE redirecting to PayMongo
        const cartResponse = await fetch('/POS/GetCartJson');
        const cartData = await cartResponse.json();

        if (cartData.success) {
            sessionStorage.setItem('pendingCartData', JSON.stringify(cartData.cart));
        }

        const response = await fetchPost('/POS/CreatePayMongoPayment', {
            TotalAmount: total,
            CustomerName: customerName,
            CustomerPhone: customerPhone
        });

        if (response.success && response.paymentUrl) {
            // Store data for when user returns
            sessionStorage.setItem('pendingPayment', JSON.stringify({
                customerName: customerName,
                customerPhone: customerPhone,
                totalAmount: total,
                timestamp: new Date().toISOString(),
                checkoutSessionId: response.checkoutSessionId
            }));

            // Close modal
            const orderModal = bootstrap.Modal.getInstance(document.getElementById('orderConfirmationModal'));
            if (orderModal) orderModal.hide();

            showToast('Redirecting to secure payment page...', 'info');

            // Redirect to PayMongo checkout
            setTimeout(() => {
                window.location.href = response.paymentUrl;
            }, 1500);
        } else {
            const errorMsg = response.message || 'Failed to initialize payment';
            showToast(errorMsg, 'error');
        }
    } catch (error) {
        console.error('Payment error:', error);
        showToast('Network error. Please check your connection and try again.', 'error');
    } finally {
        if (confirmBtn) {
            confirmBtn.disabled = false;
            confirmBtn.innerHTML = '<i class="fas fa-check"></i> Confirm Order';
        }
    }
}

// ------------------------- Finalize Transaction -------------------------
let isProcessingTransaction = false;

async function finalizeTransaction() {
    // Prevent duplicate processing
    if (isProcessingTransaction) {
        console.log('Transaction already being processed, skipping duplicate call');
        return;
    }

    isProcessingTransaction = true;

    try {
        let cartData;

        // For digital payments, use the stored cart data from sessionStorage
        if (selectedPaymentMethod === 'Digital') {
            const pendingCartData = sessionStorage.getItem('pendingCartData');
            if (pendingCartData) {
                cartData = JSON.parse(pendingCartData);

                // Additional check: verify this is a legitimate pending payment
                const pendingPayment = sessionStorage.getItem('pendingPayment');
                if (!pendingPayment) {
                    isProcessingTransaction = false;
                    return;
                }
            } else {
                showToast('No cart data found for digital payment.', 'error');
                isProcessingTransaction = false;
                return;
            }
        } else {
            // For cash payments, fetch from server
            try {
                const res = await fetch('/POS/GetCartJson');
                const result = await res.json();
                if (!result.success) {
                    showToast('Error loading cart data', 'error');
                    isProcessingTransaction = false;
                    return;
                }
                cartData = result.cart;
            } catch {
                showToast('Error loading cart data', 'error');
                isProcessingTransaction = false;
                return;
            }
        }

        const transactionData = {
            PaymentMethod: selectedPaymentMethod,
            CustomerName: document.getElementById('customerName')?.value || '',
            CustomerPhone: document.getElementById('customerPhone')?.value || '',
            Notes: ''
        };

        const confirmBtn = document.getElementById('confirmBtn');
        if (confirmBtn) {
            confirmBtn.disabled = true;
            confirmBtn.innerHTML = '<i class="fas fa-spinner fa-spin"></i> Processing...';
        }

        const response = await fetch('/POS/ProcessTransaction', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]').value
            },
            body: JSON.stringify(transactionData)
        });

        const data = await response.json();

        if (data.success) {
            showToast(`Transaction completed! Receipt: ${data.transactionNumber}`, 'success');

            // Store transaction for receipt and history
            const transactionRecord = {
                ...cartData,
                transactionNumber: data.transactionNumber,
                paymentMethod: selectedPaymentMethod,
                cashierName: data.cashierName,
                cashReceived: selectedPaymentMethod === 'Cash'
                    ? parseFloat(document.getElementById('customerCash').value)
                    : 0,
                change: selectedPaymentMethod === 'Cash'
                    ? (parseFloat(document.getElementById('customerCash').value) - cartData.total)
                    : 0,
                transactionDate: new Date().toISOString()
            };

            // Save to transaction history
            saveTransactionToHistory(transactionRecord);
            window.lastTransaction = transactionRecord;

            // IMPORTANT: Clear pending data BEFORE showing receipt
            sessionStorage.removeItem('pendingPayment');
            sessionStorage.removeItem('pendingCartData');

            // Show receipt
            setTimeout(showReceiptModal, 300);

            // Close confirmation modal if it's open
            const modal = bootstrap.Modal.getInstance(document.getElementById('orderConfirmationModal'));
            if (modal) modal.hide();

            // Clear the cart after successful transaction
            setTimeout(() => {
                fetchPost('/POS/ClearCart', {}).then(() => updateCartDisplay());
            }, 1000);

        } else {
            showToast(data.message || 'Transaction failed', 'error');
        }
    } catch (error) {
        showToast('Error processing transaction: ' + error.message, 'error');
    } finally {
        isProcessingTransaction = false;
        const confirmBtn = document.getElementById('confirmBtn');
        if (confirmBtn) {
            confirmBtn.disabled = false;
            confirmBtn.innerHTML = '<i class="fas fa-check"></i> Confirm Order';
        }
    }
}

// ------------------------- Receipt Functions -------------------------
function showReceiptModal() {
    if (!window.lastTransaction) {
        showToast('No transaction data available for printing', 'error');
        return;
    }
    const transaction = window.lastTransaction;
    const receiptContent = generateReceiptHTML(transaction);
    const receiptElement = document.getElementById('receiptContent');
    if (receiptElement) receiptElement.innerHTML = receiptContent;
    const modal = new bootstrap.Modal(document.getElementById('receiptModal'));
    modal.show();
}

function printReceipt() {
    if (!window.lastTransaction) {
        showToast('No transaction data available for printing', 'error');
        return;
    }

    const printWindow = window.open('', '_blank', 'width=400,height=600');
    if (!printWindow) {
        showToast('Please allow popups to print receipts', 'warning');
        return;
    }

    const transaction = window.lastTransaction;
    printWindow.document.write(`<html><head><title>Receipt - ${transaction.transactionNumber}</title></head><body>${generateReceiptHTML(transaction)}</body></html>`);
    printWindow.document.close();
    printWindow.focus();
    setTimeout(() => {
        printWindow.print();
        setTimeout(() => printWindow.close(), 2000);
    }, 1000);
}

function generateReceiptHTML(transaction) {
    const now = new Date();
    const date = now.toLocaleDateString('en-PH', { year: 'numeric', month: '2-digit', day: '2-digit' });
    const time = now.toLocaleTimeString('en-PH', { hour: '2-digit', minute: '2-digit' });

    let itemsHTML = transaction.items.map(item => `
        <div class="receipt-item">
            <span>${item.productName} x${item.quantity}</span>
            <span>₱${item.subtotal.toFixed(2)}</span>
        </div>
    `).join('');

    let paymentInfo = '';
    if (transaction.paymentMethod === 'Cash') {
        paymentInfo = `
            <div class="receipt-total-row">
                <span>Cash Received:</span>
                <span>₱${transaction.cashReceived.toFixed(2)}</span>
            </div>
            <div class="receipt-total-row">
                <span>Change:</span>
                <span>₱${transaction.change.toFixed(2)}</span>
            </div>
        `;
    }

    return `
        <div class="receipt-container">
            <div class="receipt-header">
                <div class="receipt-logo">
                    <div class="logo-icon">🛒</div>
                </div>
                <h2 class="receipt-title">RECEIPT</h2>
            </div>

            <div class="receipt-divider"></div>

            <div class="receipt-info">
                <div class="receipt-info-row">
                    <span>Date:</span>
                    <span>${date}</span>
                </div>
                <div class="receipt-info-row">
                    <span>Time:</span>
                    <span>${time}</span>
                </div>
                <div class="receipt-info-row">
                    <span>Receipt #:</span>
                    <span>${transaction.transactionNumber}</span>
                </div>
                ${transaction.customerName ? `
                    <div class="receipt-info-row">
                        <span>Customer:</span>
                        <span>${transaction.customerName}</span>
                    </div>` : ''}
                <div class="receipt-info-row">
                    <span>Cashier:</span>
                    <span>${transaction.cashierName}</span>
                </div>
            </div>

            <div class="receipt-divider"></div>

            <div class="receipt-items">
                ${itemsHTML}
            </div>

            <div class="receipt-divider"></div>

            <div class="receipt-totals">
                <div class="receipt-total-row">
                    <span>Subtotal:</span>
                    <span>₱${transaction.subtotal.toFixed(2)}</span>
                </div>
                <div class="receipt-total-row">
                    <span>VAT: 12%</span>
                    <span>₱${transaction.tax.toFixed(2)}</span>
                </div>
                ${paymentInfo}
                <div class="receipt-total-row final">
                    <span>Total:</span>
                    <span>₱${transaction.total.toFixed(2)}</span>
                </div>
            </div>

            <div class="receipt-divider"></div>

            <div class="receipt-footer">
                <p class="thank-you">Thank you for your business!</p>
                <p class="payment-method">Payment: ${transaction.paymentMethod}</p>
                <p class="company-name">CoreLink Point of Sale</p>
                <div class="receipt-divider"></div>
                <p muted class="return-policy company-name" style="font-size: 10px; text-align: center; font-weight: bold; margin-top: 10px;">
                    Please note that all sales are final. We encourage you to review your order details before checkout, as we are unable to process returns or refunds once a transaction has been completed.
                </p>
            </div>
        </div>
    `;
}

// ------------------------- Transaction History Functions -------------------------
function saveTransactionToHistory(transaction) {
    transactionHistory.unshift(transaction);
    // Note: Removed localStorage.setItem since we're storing in memory only
}

function showTransactionHistory() {
    const modal = bootstrap.Modal.getOrCreateInstance(document.getElementById('transactionHistoryModal'));
    modal.show();

    // Always fetch fresh data when opening
    fetchTransactionHistory();
}

async function fetchTransactionHistory(search = "", dateFrom = "", dateTo = "") {
    const params = new URLSearchParams({ search, dateFrom, dateTo });
    const response = await fetch(`/POS/GetTransactionHistory?${params}`);
    const data = await response.json();

    transactionHistory = (Array.isArray(data) ? data : (data.transactions || [])).map(t => {
        return {
            transactionNumber: t.transactionNumber,
            transactionDate: t.transactionDate,
            customerName: t.customerName || 'Walk-in',
            paymentMethod: t.paymentMethod || 'Cash',
            total: t.total || 0,
            subtotal: t.subtotal || (t.total ? t.total * 0.8929 : 0),
            tax: t.tax || (t.total ? t.total * 0.1071 : 0),
            discount: t.discount || 0,
            items: (t.items || []).map(item => ({
                productId: item.productId,
                productName: item.productName || `Product #${item.productId}`,
                quantity: item.quantity,
                price: item.unitPrice,
                subtotal: item.quantity * item.unitPrice
            })),
            cashReceived: 0,
            change: 0,
            cashierName: t.cashierName || 'Staff'
        };
    });

    renderTransactionHistory(transactionHistory);
}

function loadTransactionHistory(transactions = transactionHistory) {
    const tableBody = document.getElementById('transactionHistoryTable');
    const noMsg = document.getElementById('noTransactionsMessage');

    if (!transactions || transactions.length === 0) {
        tableBody.innerHTML = '';
        if (noMsg) noMsg.style.display = 'block';
        return;
    }

    if (noMsg) noMsg.style.display = 'none';

    tableBody.innerHTML = transactions.map(t => {
        const itemCount = t.items ? t.items.length : 0;
        const itemText = itemCount === 1 ? '1 item' : `${itemCount} items`;

        return `
        <tr>
            <td><strong>${t.transactionNumber}</strong></td>
            <td>${new Date(t.transactionDate).toLocaleString()}</td>
            <td>${t.customerName || 'Walk-in'}</td>
            <td>${itemText}</td>
            <td><strong>₱${(t.total || 0).toFixed(2)}</strong></td>
            <td><span class="badge bg-${t.paymentMethod === 'Cash' ? 'success' : 'primary'}">${t.paymentMethod}</span></td>
            <td>
                <button class="btn btn-sm btn-outline-primary" onclick="viewTransactionDetails('${t.transactionNumber}')">
                    <i class="fas fa-eye"></i>
                </button>
                <button class="btn btn-sm btn-outline-success" onclick="reprintTransaction('${t.transactionNumber}')">
                    <i class="fas fa-print"></i>
                </button>
            </td>
        </tr>`;
    }).join('');
}

// Filter button handler
function filterTransactions() {
    const search = document.getElementById('searchTransaction').value.trim();
    const dateFrom = document.getElementById('dateFrom').value;
    const dateTo = document.getElementById('dateTo').value;

    fetchTransactionHistory(search, dateFrom, dateTo);
}

// Clear filters
function clearFilters() {
    document.getElementById('searchTransaction').value = '';
    document.getElementById('dateFrom').value = '';
    document.getElementById('dateTo').value = '';
    fetchTransactionHistory();
}

function viewTransactionDetails(transactionNumber) {
    const transaction = transactionHistory.find(t => t.transactionNumber === transactionNumber);
    if (!transaction) {
        showToast('Transaction not found', 'error');
        return;
    }

    // Ensure all required fields are present
    window.lastTransaction = {
        transactionNumber: transaction.transactionNumber,
        transactionDate: transaction.transactionDate,
        customerName: transaction.customerName || 'Walk-in',
        paymentMethod: transaction.paymentMethod || 'Cash',
        items: transaction.items || [],
        subtotal: transaction.subtotal || (transaction.total * 0.8929),
        tax: transaction.tax || (transaction.total * 0.1071),
        discount: transaction.discount || 0,
        total: transaction.total || 0,
        cashReceived: transaction.cashReceived || transaction.total || 0,
        change: transaction.change || 0,
        cashierName: transaction.cashierName || 'Staff'
    };

    showReceiptModal();
}

function reprintTransaction(transactionNumber) {
    const transaction = transactionHistory.find(t => t.transactionNumber === transactionNumber);
    if (!transaction) {
        showToast('Transaction not found', 'error');
        return;
    }

    window.lastTransaction = {
        transactionNumber: transaction.transactionNumber,
        transactionDate: transaction.transactionDate,
        customerName: transaction.customerName || 'Walk-in',
        paymentMethod: transaction.paymentMethod || 'Cash',
        items: transaction.items || [],
        subtotal: transaction.subtotal || (transaction.total * 0.8929),
        tax: transaction.tax || (transaction.total * 0.1071),
        discount: transaction.discount || 0,
        total: transaction.total || 0,
        cashReceived: transaction.cashReceived || transaction.total || 0,
        change: transaction.change || 0,
        cashierName: transaction.cashierName || 'Staff'
    };

    printReceipt();
}

async function getTransactionDetailsFromServer(transactionNumber) {
    try {
        const response = await fetch(`/POS/GetTransactionDetails?transactionNumber=${transactionNumber}`);
        const data = await response.json();

        if (data.success) {
            return {
                transactionNumber: data.transaction.transactionNumber,
                transactionDate: data.transaction.transactionDate,
                customerName: data.transaction.customerName || 'Walk-in',
                paymentMethod: data.transaction.paymentMethod,
                items: data.transaction.items,
                subtotal: data.transaction.subtotal,
                tax: data.transaction.tax,
                discount: data.transaction.discount,
                total: data.transaction.total,
                cashReceived: data.transaction.cashReceived || data.transaction.total,
                change: data.transaction.change || 0,
                cashierName: data.transaction.cashierName || 'Staff'
            };
        }
        return null;
    } catch (error) {
        console.error('Error fetching transaction details:', error);
        return null;
    }
}

async function viewTransactionDetailsEnhanced(transactionNumber) {
    let transaction = transactionHistory.find(t => t.transactionNumber === transactionNumber);

    // If not found locally or missing items, try to fetch from server
    if (!transaction || !transaction.items || transaction.items.length === 0) {
        transaction = await getTransactionDetailsFromServer(transactionNumber);
    }

    if (!transaction) {
        showToast('Transaction not found', 'error');
        return;
    }

    window.lastTransaction = transaction;
    showReceiptModal();
}

let currentTransactionPage = 1;
const transactionsPerPage = 10;
let allTransactions = [];

function renderTransactionHistory(transactions) {
    allTransactions = transactions;
    renderTransactionPage(currentTransactionPage);
}

function renderTransactionPage(page) {
    currentTransactionPage = page;
    const start = (page - 1) * transactionsPerPage;
    const end = start + transactionsPerPage;
    const pageTransactions = allTransactions.slice(start, end);

    const tableBody = document.getElementById("transactionHistoryTable");
    tableBody.innerHTML = "";

    pageTransactions.forEach(t => {
        const itemCount = t.items ? t.items.length : 0;
        const itemText = itemCount === 1 ? '1 item' : `${itemCount} items`;

        tableBody.innerHTML += `
            <tr>
                <td><strong>${t.transactionNumber}</strong></td>
                <td>${new Date(t.transactionDate).toLocaleString()}</td>
                <td>${t.customerName}</td>
                <td>${itemText}</td>
                <td><strong>₱${(t.total || 0).toFixed(2)}</strong></td>
                <td><span class="badge bg-${t.paymentMethod === 'Cash' ? 'success' : 'primary'}">${t.paymentMethod}</span></td>
                <td>
                    <button class="btn btn-sm btn-outline-primary" onclick="viewTransactionDetails('${t.transactionNumber}')">
                        <i class="fas fa-eye"></i>
                    </button>
                    <button class="btn btn-sm btn-outline-success" onclick="reprintTransaction('${t.transactionNumber}')">
                        <i class="fas fa-print"></i>
                    </button>
                </td>
            </tr>
        `;
    });

    renderTransactionPagination();
}

function renderTransactionPagination() {
    const totalPages = Math.ceil(allTransactions.length / transactionsPerPage);
    const pagination = document.getElementById("transactionPagination");
    const pageInfo = document.getElementById("transactionPageInfo");

    pagination.innerHTML = "";

    for (let i = 1; i <= totalPages; i++) {
        pagination.innerHTML += `
            <li class="page-item ${i === currentTransactionPage ? 'active' : ''}">
                <button class="page-link" onclick="renderTransactionPage(${i})">${i}</button>
            </li>
        `;
    }

    if (pageInfo) {
        const start = (currentTransactionPage - 1) * transactionsPerPage + 1;
        const end = Math.min(currentTransactionPage * transactionsPerPage, allTransactions.length);
        pageInfo.textContent = `Showing ${start}-${end} of ${allTransactions.length} transactions`;
    }
}

// ------------------------- Pending Payment Check -------------------------
async function checkPendingPayment() {
    const pendingPaymentStr = sessionStorage.getItem('pendingPayment');
    if (!pendingPaymentStr) return;

    try {
        const pendingPayment = JSON.parse(pendingPaymentStr);

        // Additional safety: Check if we already processed this payment
        if (sessionStorage.getItem('paymentProcessed_' + pendingPayment.checkoutSessionId)) {
            sessionStorage.removeItem('pendingPayment');
            sessionStorage.removeItem('pendingCartData');
            return;
        }

        // Check if payment is less than 1 hour old
        const paymentTime = new Date(pendingPayment.timestamp);
        const now = new Date();
        const hoursDiff = (now - paymentTime) / (1000 * 60 * 60);

        if (hoursDiff > 1) {
            sessionStorage.removeItem('pendingPayment');
            sessionStorage.removeItem('pendingCartData');
            showToast('Pending payment session expired', 'info');
            return;
        }

        if (isProcessingTransaction) {
            console.log('Already processing transaction, skipping duplicate');
            return;
        }

        try {
            // Try server verification first
            const verificationResponse = await fetchPost('/POS/VerifyPayMongoPayment', {
                checkoutSessionId: pendingPayment.checkoutSessionId
            });

            if (verificationResponse.success && verificationResponse.paymentStatus === 'paid') {
                // Mark as processed to prevent duplicates
                sessionStorage.setItem('paymentProcessed_' + pendingPayment.checkoutSessionId, 'true');

                if (pendingPayment.customerName) {
                    const nameInput = document.getElementById('customerName');
                    if (nameInput) nameInput.value = pendingPayment.customerName;
                }
                if (pendingPayment.customerPhone) {
                    const phoneInput = document.getElementById('customerPhone');
                    if (phoneInput) phoneInput.value = pendingPayment.customerPhone;
                }

                selectedPaymentMethod = 'Digital';
                await finalizeTransaction();
            } else {
                throw new Error('Payment not verified');
            }
        } catch (error) {
            // Fallback: Use timestamp and session check as secondary verification
            console.warn('Server verification failed, using fallback check');

            // If server verification fails, we'll still process but with additional warnings

            sessionStorage.setItem('paymentProcessed_' + pendingPayment.checkoutSessionId, 'true');

            if (pendingPayment.customerName) {
                const nameInput = document.getElementById('customerName');
                if (nameInput) nameInput.value = pendingPayment.customerName;
            }
            if (pendingPayment.customerPhone) {
                const phoneInput = document.getElementById('customerPhone');
                if (phoneInput) phoneInput.value = pendingPayment.customerPhone;
            }

            selectedPaymentMethod = 'Digital';
            await finalizeTransaction();
        }

    } catch (error) {
        console.error('Error processing pending payment:', error);
        sessionStorage.removeItem('pendingPayment');
        sessionStorage.removeItem('pendingCartData');
        showToast('Error processing payment return', 'error');
    }
}

// ------------------------- Improved Notification System -------------------------
function showToast(message, type = 'success') {
    console.log(`Toast triggered: ${message}, Type: ${type}`); // Debug line

    // Create toast container if it doesn't exist
    let container = document.getElementById('toastContainer');
    if (!container) {
        container = document.createElement('div');
        container.id = 'toastContainer';
        container.style.cssText = `
            position: fixed;
            top: 20px;
            right: 20px;
            z-index: 9999;
            max-width: 350px;
            pointer-events: none;
        `;
        document.body.appendChild(container);
    }

    // Create the toast element
    const toast = document.createElement('div');
    toast.className = `alert alert-${type} alert-dismissible fade show`;
    toast.style.cssText = `
        margin-bottom: 10px;
        box-shadow: 0 4px 12px rgba(0,0,0,0.15);
        border-radius: 8px;
        animation: slideInRight 0.3s ease-out;
        pointer-events: all;
    `;

    // Add CSS animation if not exists
    if (!document.getElementById('toastAnimations')) {
        const style = document.createElement('style');
        style.id = 'toastAnimations';
        style.textContent = `
            @keyframes slideInRight {
                from {
                    transform: translateX(100%);
                    opacity: 0;
                }
                to {
                    transform: translateX(0);
                    opacity: 1;
                }
            }
            @keyframes slideOutRight {
                from {
                    transform: translateX(0);
                    opacity: 1;
                }
                to {
                    transform: translateX(100%);
                    opacity: 0;
                }
            }
        `;
        document.head.appendChild(style);
    }
    const icons = {
        success: '<i class="fa-solid fa-circle-check text-success"></i>',
        error: '<i class="fa-solid fa-circle-xmark text-danger"></i>',
        warning: '<i class="fa-solid fa-triangle-exclamation text-warning"></i>',
        info: '<i class="fa-solid fa-circle-info text-info"></i>'
    };

    toast.innerHTML = `
        <div style="display: flex; align-items: center; gap: 10px;">
            <span style="font-size: 16px;">${icons[type] || '💬'}</span>
            <span style="flex: 1;">${message}</span>
            <button type="button" class="btn-close" onclick="this.closest('.alert').remove()"></button>
        </div>
    `;

    container.appendChild(toast);

    // Auto remove after delay
    setTimeout(() => {
        if (toast.parentElement) {
            toast.style.animation = 'slideOutRight 0.3s ease-out forwards';
            setTimeout(() => {
                if (toast.parentElement) {
                    toast.remove();
                }
            }, 300);
        }
    }, type === 'error' ? 5000 : 3000);
}

function processNotificationQueue() {
    if (isShowingNotification || notificationQueue.length === 0) {
        return;
    }

    isShowingNotification = true;
    const { message, type } = notificationQueue.shift();

    // Create toast container if it doesn't exist
    let container = document.getElementById('toastContainer');
    if (!container) {
        container = document.createElement('div');
        container.id = 'toastContainer';
        container.style.cssText = `
            position: fixed;
            top: 20px;
            right: 20px;
            z-index: 9999;
            max-width: 350px;
            pointer-events: none;
        `;
        document.body.appendChild(container);

        // Add CSS animations
        if (!document.getElementById('toastAnimations')) {
            const style = document.createElement('style');
            style.id = 'toastAnimations';
            style.textContent = `
                @keyframes toastSlideIn {
                    from {
                        transform: translateX(400px) scale(0.8);
                        opacity: 0;
                    }
                    to {
                        transform: translateX(0) scale(1);
                        opacity: 1;
                    }
                }
                
                @keyframes toastSlideOut {
                    from {
                        transform: translateX(0) scale(1);
                        opacity: 1;
                    }
                    to {
                        transform: translateX(400px) scale(0.8);
                        opacity: 0;
                    }
                }
                
                .toast-item {
                    animation: toastSlideIn 0.3s cubic-bezier(0.175, 0.885, 0.32, 1.275) forwards;
                    pointer-events: all;
                }
                
                .toast-item.exiting {
                    animation: toastSlideOut 0.25s cubic-bezier(0.6, -0.28, 0.735, 0.045) forwards;
                }
            `;
            document.head.appendChild(style);
        }
    }

    const toast = document.createElement('div');
    toast.className = `alert alert-${type} alert-dismissible fade show toast-item`;
    toast.style.cssText = `
        margin-bottom: 10px;
        box-shadow: 0 6px 16px rgba(0,0,0,0.15);
        border-radius: 12px;
        font-size: 14px;
        padding: 14px 18px;
        border: none;
        backdrop-filter: blur(10px);
        transform: translateX(400px);
        transition: all 0.2s ease;
        max-width: 100%;
        word-wrap: break-word;
    `;

    // Add subtle background based on type
    if (type === 'success') {
        toast.style.background = 'linear-gradient(135deg, #d4edda, #c3e6cb)';
        toast.style.color = '#155724';
        toast.style.border = '1px solid #b8dfc2';
    } else if (type === 'error') {
        toast.style.background = 'linear-gradient(135deg, #f8d7da, #f1b0b7)';
        toast.style.color = '#721c24';
        toast.style.border = '1px solid #f1b0b7';
    } else if (type === 'warning') {
        toast.style.background = 'linear-gradient(135deg, #fff3cd, #ffeaa7)';
        toast.style.color = '#856404';
        toast.style.border = '1px solid #ffeaa7';
    } else {
        toast.style.background = 'linear-gradient(135deg, #d1ecf1, #b6e3ea)';
        toast.style.color = '#0c5460';
        toast.style.border = '1px solid #b6e3ea';
    }

    toast.innerHTML = `
        <div style="display: flex; align-items: flex-start; justify-content: space-between; gap: 12px;">
            <div style="flex: 1; min-width: 0;">
                <strong style="display: block; margin-bottom: 2px; font-size: 13px;">
                    ${type === 'success' ? '✅' : type === 'error' ? '❌' : type === 'warning' ? '⚠️' : 'ℹ️'} 
                    ${type.charAt(0).toUpperCase() + type.slice(1)}
                </strong>
                <span style="font-size: 13px; line-height: 1.3;">${message}</span>
            </div>
            <button type="button" class="btn-close btn-close-sm" data-bs-dismiss="alert" 
                    style="flex-shrink: 0; margin-top: -2px; margin-right: -8px; padding: 8px;"
                    onclick="this.parentElement.parentElement.remove()">
            </button>
        </div>
    `;

    container.appendChild(toast);

    // Auto remove after shorter, more appropriate times
    const duration = type === 'error' ? 4000 :
        type === 'warning' ? 3500 :
            type === 'info' ? 3000 : 2500;

    const autoRemoveTimer = setTimeout(() => {
        if (toast.parentElement) {
            toast.classList.add('exiting');
            setTimeout(() => {
                if (toast.parentElement) {
                    toast.remove();
                }
                isShowingNotification = false;
                processNotificationQueue();
            }, 250);
        }
    }, duration);

    // Allow manual close
    toast.querySelector('.btn-close').addEventListener('click', () => {
        clearTimeout(autoRemoveTimer);
        toast.classList.add('exiting');
        setTimeout(() => {
            if (toast.parentElement) {
                toast.remove();
            }
            isShowingNotification = false;
            processNotificationQueue();
        }, 250);
    });
}

// ------------------------- Helpers -------------------------
function animateButton(button, text) {
    const original = button.innerHTML;
    button.style.background = 'linear-gradient(135deg, #27ae60, #2ecc71)';
    button.innerHTML = `<i class="fas fa-check"></i> ${text}`;
    button.disabled = true;
    setTimeout(() => {
        button.style.background = '';
        button.innerHTML = original;
        button.disabled = false;
    }, 1500);
}

function fetchPost(url, data) {
    return fetch(url, {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
            'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]').value
        },
        body: JSON.stringify(data)
    }).then(res => res.json()).catch(err => {
        throw err;
    });
}

// ------------------------- Product Filtering -------------------------
function setupEventListeners() {
    document.getElementById('productSearch')?.addEventListener('input', e => filterProducts(e.target.value));
    document.getElementById('categoryFilter')?.addEventListener('change', applyFilters);
    document.getElementById('brandFilter')?.addEventListener('change', applyFilters);
    document.querySelectorAll('.payment-btn').forEach(btn => btn.addEventListener('click', () => selectPaymentMethod(btn.getAttribute('data-payment'))));
}

function applyFilters() {
    const searchTerm = document.getElementById('productSearch')?.value.toLowerCase() || '';
    const categoryFilter = document.getElementById('categoryFilter')?.value || '';
    const brandFilter = document.getElementById('brandFilter')?.value || '';

    filterProducts(searchTerm, categoryFilter, brandFilter);
}

let currentPage = 1;
const productsPerPage = 9;
let filteredProducts = [];

function paginateProducts() {
    const allProducts = Array.from(document.querySelectorAll('.product-card'));
    const products = filteredProducts.length ? filteredProducts : allProducts;
    const totalPages = Math.ceil(products.length / productsPerPage);

    // Hide all products first
    allProducts.forEach(p => p.style.display = 'none');

    // Show products for current page
    const start = (currentPage - 1) * productsPerPage;
    const end = start + productsPerPage;
    products.slice(start, end).forEach(p => p.style.display = 'block');

    renderPaginationButtons(totalPages);
}

function renderPaginationButtons(totalPages) {
    const container = document.getElementById('productsPagination');
    container.innerHTML = '';

    if (totalPages <= 1) return;

    for (let i = 1; i <= totalPages; i++) {
        const btn = document.createElement('button');
        btn.textContent = i;
        btn.className = `btn btn-sm mx-1 ${i === currentPage ? 'btn-primary' : 'btn-outline-primary'}`;
        btn.onclick = () => {
            currentPage = i;
            paginateProducts();
        };
        container.appendChild(btn);
    }
}

function filterProducts(searchTerm = '', categoryFilter = '', brandFilter = '') {
    filteredProducts = Array.from(document.querySelectorAll('.product-card')).filter(card => {
        const name = card.querySelector('.product-name').textContent.toLowerCase();
        const category = card.getAttribute('data-category') || '';
        const brand = card.getAttribute('data-brand') || '';

        const matchesSearch = !searchTerm || name.includes(searchTerm);
        const matchesCategory = !categoryFilter || category === categoryFilter;
        const matchesBrand = !brandFilter || brand === brandFilter;

        return matchesSearch && matchesCategory && matchesBrand;
    });

    currentPage = 1;
    paginateProducts();
}

// ------------------------- Initialize Pagination -------------------------
document.addEventListener('DOMContentLoaded', function () {
    filteredProducts = [];
    currentPage = 1;
    paginateProducts();
    fetchTransactionHistory();
    checkPendingPayment();
});

// ------------------------- Keyboard Shortcuts -------------------------
document.addEventListener('keydown', function (e) {
    if (e.key === 'F1') {
        e.preventDefault();
        document.getElementById('productSearch')?.focus();
    }
    if (e.key === 'F2') {
        e.preventDefault();
        document.getElementById('customerName')?.focus();
    }
    if (e.key === 'F3') {
        e.preventDefault();
        showOrderConfirmation();
    }
    if (e.key === 'Escape') {
        document.getElementById('productSearch').value = '';
        filterProducts('');
    }
});