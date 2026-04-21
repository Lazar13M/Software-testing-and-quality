async function loadBooksForSelect() {
    try {
        const books = await api('/books');
        const select = document.getElementById('reservation-book-select');
        select.textContent = '';
        const defaultOpt = document.createElement('option');
        defaultOpt.value = '';
        defaultOpt.textContent = 'Select Book';
        select.appendChild(defaultOpt);
        books.forEach(b => {
            const opt = document.createElement('option');
            opt.value = b.id;
            opt.textContent = b.title;
            select.appendChild(opt);
        });
    } catch (err) {
        showToast(err.message, 'error');
    }
}

async function loadReservationQueue() {
    const bookId = document.getElementById('reservation-book-select').value;
    if (!bookId) return showToast('Please select a book', 'error');
    try {
        const reservations = await api(`/reservations/queue/${bookId}`);
        renderReservations(reservations);
    } catch (err) {
        showToast(err.message, 'error');
    }
}

function renderReservations(reservations) {
    const container = document.getElementById('reservations-list');
    container.textContent = '';
    if (!reservations.length) {
        const empty = document.createElement('div');
        empty.className = 'empty-state';
        empty.textContent = 'No pending reservations.';
        container.appendChild(empty);
        return;
    }
    reservations.forEach((r, i) => {
        const card = document.createElement('div');
        card.className = 'card';

        const pos = document.createElement('h3');
        pos.textContent = 'Position #' + (i + 1);
        card.appendChild(pos);

        const member = document.createElement('p');
        member.innerHTML = '<strong>Member:</strong> ' + escapeHtml(r.member?.fullName || ('Member #' + r.memberId));
        card.appendChild(member);

        const reserved = document.createElement('p');
        reserved.innerHTML = '<strong>Reserved:</strong> ' + escapeHtml(formatDate(r.reservationDate));
        card.appendChild(reserved);

        const status = document.createElement('p');
        const statusNames = { 0: 'Pending', 1: 'Fulfilled', 2: 'Cancelled' };
        const statusClasses = { 0: 'badge-pending', 1: 'badge-fulfilled', 2: 'badge-cancelled' };
        const badge = document.createElement('span');
        badge.className = 'badge ' + (statusClasses[r.status] || 'badge-pending');
        badge.textContent = statusNames[r.status] || 'Unknown';
        status.appendChild(badge);
        card.appendChild(status);

        if (r.status === 0) {
            const actions = document.createElement('div');
            actions.className = 'card-actions';
            const cancelBtn = document.createElement('button');
            cancelBtn.className = 'btn btn-danger';
            cancelBtn.textContent = 'Cancel';
            cancelBtn.addEventListener('click', () => cancelReservation(r.id));
            actions.appendChild(cancelBtn);
            card.appendChild(actions);
        }

        container.appendChild(card);
    });
}

async function cancelReservation(id) {
    try {
        await api(`/reservations/${id}`, { method: 'DELETE' });
        showToast('Reservation cancelled.');
        loadReservationQueue();
    } catch (err) {
        showToast(err.message, 'error');
    }
}

async function showReserveForm() {
    let members = [];
    let books = [];
    try {
        members = await api('/members');
        books = await api('/books');
    } catch (err) {
        showToast(err.message, 'error');
        return;
    }

    const memberOptions = members.map(m =>
        `<option value="${m.id}">${escapeHtml(m.fullName)}</option>`
    ).join('');

    const bookOptions = books.map(b =>
        `<option value="${b.id}">${escapeHtml(b.title)}</option>`
    ).join('');

    openModal('Reserve a Book', `
        <form id="reserve-form">
            <div class="form-group">
                <label for="reserve-member-id">Member</label>
                <select id="reserve-member-id" required>
                    <option value="">Select Member</option>
                    ${memberOptions}
                </select>
            </div>
            <div class="form-group">
                <label for="reserve-book-id">Book</label>
                <select id="reserve-book-id" required>
                    <option value="">Select Book</option>
                    ${bookOptions}
                </select>
            </div>
            <button type="submit" class="btn btn-primary" style="width:100%">Reserve</button>
        </form>
    `);
    document.getElementById('reserve-form').addEventListener('submit', async (e) => {
        e.preventDefault();
        const memberId = parseInt(document.getElementById('reserve-member-id').value);
        const bookId = parseInt(document.getElementById('reserve-book-id').value);
        if (!memberId || !bookId) {
            showToast('Please select both a member and a book.', 'error');
            return;
        }
        try {
            const reservation = await api('/reservations', {
                method: 'POST',
                body: JSON.stringify({ memberId, bookId }),
            });
            closeModal();
            const statusText = reservation.status === 1 ? 'Book was available - borrowed directly!' : 'Book reserved - added to queue.';
            showToast(statusText);
        } catch (err) {
            showToast(err.message, 'error');
        }
    });
}

document.getElementById('btn-view-queue').addEventListener('click', loadReservationQueue);
document.getElementById('btn-reserve-book').addEventListener('click', showReserveForm);
