async function loadMembersForSelect() {
    try {
        const members = await api('/members');
        const select = document.getElementById('loan-member-select');
        select.textContent = '';
        const defaultOpt = document.createElement('option');
        defaultOpt.value = '';
        defaultOpt.textContent = 'Select Member';
        select.appendChild(defaultOpt);
        members.forEach(m => {
            const opt = document.createElement('option');
            opt.value = m.id;
            opt.textContent = m.fullName;
            select.appendChild(opt);
        });
    } catch (err) {
        showToast(err.message, 'error');
    }
}

async function loadActiveLoans() {
    const memberId = document.getElementById('loan-member-select').value;
    if (!memberId) return showToast('Please select a member', 'error');
    try {
        const loans = await api(`/loans/active/${memberId}`);
        renderLoans(loans, true);
    } catch (err) {
        showToast(err.message, 'error');
    }
}

async function loadLoanHistory() {
    const memberId = document.getElementById('loan-member-select').value;
    if (!memberId) return showToast('Please select a member', 'error');
    try {
        const loans = await api(`/loans/history/${memberId}`);
        renderLoans(loans, false);
    } catch (err) {
        showToast(err.message, 'error');
    }
}

function renderLoans(loans, showActions) {
    const container = document.getElementById('loans-list');
    container.textContent = '';
    if (!loans.length) {
        const empty = document.createElement('div');
        empty.className = 'empty-state';
        empty.textContent = 'No loans found.';
        container.appendChild(empty);
        return;
    }
    loans.forEach(l => {
        const isOverdue = !l.returnDate && new Date(l.dueDate) < new Date();
        const card = document.createElement('div');
        card.className = 'card';

        const title = document.createElement('h3');
        title.textContent = l.book?.title || ('Book #' + l.bookId);
        card.appendChild(title);

        const loanDate = document.createElement('p');
        loanDate.innerHTML = '<strong>Loan Date:</strong> ' + escapeHtml(formatDate(l.loanDate));
        card.appendChild(loanDate);

        const dueDate = document.createElement('p');
        dueDate.innerHTML = '<strong>Due Date:</strong> ' + escapeHtml(formatDate(l.dueDate)) +
            (isOverdue ? ' <span class="badge badge-overdue">Overdue</span>' : '');
        card.appendChild(dueDate);

        const returnDate = document.createElement('p');
        returnDate.innerHTML = '<strong>Return Date:</strong> ' + (l.returnDate ? escapeHtml(formatDate(l.returnDate)) : 'Not returned');
        card.appendChild(returnDate);

        if (l.fineAmount > 0) {
            const fine = document.createElement('p');
            fine.className = 'fine-amount';
            fine.textContent = 'Fine: ' + l.fineAmount + ' RSD';
            card.appendChild(fine);
        }

        if (showActions && !l.returnDate) {
            const actions = document.createElement('div');
            actions.className = 'card-actions';

            const returnBtn = document.createElement('button');
            returnBtn.className = 'btn btn-success';
            returnBtn.textContent = 'Return Book';
            returnBtn.addEventListener('click', () => returnBook(l.id));
            actions.appendChild(returnBtn);

            const fineBtn = document.createElement('button');
            fineBtn.className = 'btn';
            fineBtn.textContent = 'Check Fine';
            fineBtn.addEventListener('click', () => checkFine(l.id));
            actions.appendChild(fineBtn);

            card.appendChild(actions);
        }

        container.appendChild(card);
    });
}

async function returnBook(loanId) {
    try {
        const loan = await api(`/loans/return/${loanId}`, { method: 'POST' });
        showToast(loan.fineAmount > 0 ? `Book returned. Fine: ${loan.fineAmount} RSD` : 'Book returned successfully!');
        loadActiveLoans();
    } catch (err) {
        showToast(err.message, 'error');
    }
}

async function checkFine(loanId) {
    try {
        const data = await api(`/loans/${loanId}/fine`);
        showToast(`Current fine: ${data.fineAmount} RSD`, data.fineAmount > 0 ? 'error' : 'success');
    } catch (err) {
        showToast(err.message, 'error');
    }
}

async function showBorrowForm() {
    let members = [];
    let books = [];
    try {
        members = await api('/members');
        books = await api('/books/available');
    } catch (err) {
        showToast(err.message, 'error');
        return;
    }

    const selectedMemberId = document.getElementById('loan-member-select').value;

    const memberOptions = members.map(m =>
        `<option value="${m.id}" ${m.id == selectedMemberId ? 'selected' : ''}>${escapeHtml(m.fullName)}</option>`
    ).join('');

    const bookOptions = books.map(b =>
        `<option value="${b.id}">${escapeHtml(b.title)} (${b.availableCopies} available)</option>`
    ).join('');

    openModal('Borrow a Book', `
        <form id="borrow-form">
            <div class="form-group">
                <label for="borrow-member-id">Member</label>
                <select id="borrow-member-id" required>
                    <option value="">Select Member</option>
                    ${memberOptions}
                </select>
            </div>
            <div class="form-group">
                <label for="borrow-book-id">Book</label>
                <select id="borrow-book-id" required>
                    <option value="">Select Book</option>
                    ${bookOptions}
                </select>
            </div>
            <button type="submit" class="btn btn-primary" style="width:100%">Borrow</button>
        </form>
    `);
    document.getElementById('borrow-form').addEventListener('submit', async (e) => {
        e.preventDefault();
        const memberId = parseInt(document.getElementById('borrow-member-id').value);
        const bookId = parseInt(document.getElementById('borrow-book-id').value);
        if (!memberId || !bookId) {
            showToast('Please select both a member and a book.', 'error');
            return;
        }
        try {
            await api('/loans/borrow', {
                method: 'POST',
                body: JSON.stringify({ memberId, bookId }),
            });
            closeModal();
            showToast('Book borrowed successfully!');
            // Sync dropdown selection and refresh
            document.getElementById('loan-member-select').value = memberId;
            loadActiveLoans();
        } catch (err) {
            showToast(err.message, 'error');
        }
    });
}

document.getElementById('btn-active-loans').addEventListener('click', loadActiveLoans);
document.getElementById('btn-loan-history').addEventListener('click', loadLoanHistory);
document.getElementById('btn-borrow-book').addEventListener('click', showBorrowForm);
