async function loadBooks() {
    try {
        const books = await api('/books');
        renderBooks(books);
    } catch (err) {
        showToast(err.message, 'error');
    }
}

async function loadAvailableBooks() {
    try {
        const books = await api('/books/available');
        renderBooks(books);
    } catch (err) {
        showToast(err.message, 'error');
    }
}

async function searchBooks() {
    const query = document.getElementById('book-search').value.trim();
    if (!query) return loadBooks();
    try {
        const books = await api(`/books/search?q=${encodeURIComponent(query)}`);
        renderBooks(books);
    } catch (err) {
        showToast(err.message, 'error');
    }
}

function renderBooks(books) {
    const container = document.getElementById('books-list');
    if (!books.length) {
        container.textContent = '';
        const empty = document.createElement('div');
        empty.className = 'empty-state';
        empty.textContent = 'No books found.';
        container.appendChild(empty);
        return;
    }
    container.textContent = '';
    books.forEach(b => {
        const card = document.createElement('div');
        card.className = 'card';

        const title = document.createElement('h3');
        title.textContent = b.title;
        card.appendChild(title);

        const author = document.createElement('p');
        author.innerHTML = '<strong>Author:</strong> ' + escapeHtml(b.author);
        card.appendChild(author);

        const isbn = document.createElement('p');
        isbn.innerHTML = '<strong>ISBN:</strong> ' + escapeHtml(b.isbn);
        card.appendChild(isbn);

        const yearGenre = document.createElement('p');
        yearGenre.innerHTML = '<strong>Year:</strong> ' + escapeHtml(String(b.year)) + ' | <strong>Genre:</strong> ' + escapeHtml(b.genre || '-');
        card.appendChild(yearGenre);

        const copies = document.createElement('p');
        const badgeClass = b.availableCopies > 0 ? 'badge-available' : 'badge-unavailable';
        const badgeText = b.availableCopies > 0 ? 'Available' : 'Unavailable';
        copies.innerHTML = '<strong>Copies:</strong> ' + escapeHtml(String(b.availableCopies)) + '/' + escapeHtml(String(b.totalCopies)) +
            ' <span class="badge ' + badgeClass + '">' + badgeText + '</span>';
        card.appendChild(copies);

        const actions = document.createElement('div');
        actions.className = 'card-actions';
        const editBtn = document.createElement('button');
        editBtn.className = 'btn';
        editBtn.textContent = 'Edit';
        editBtn.addEventListener('click', () => showEditBookForm(b));
        actions.appendChild(editBtn);
        card.appendChild(actions);

        container.appendChild(card);
    });
}

function showEditBookForm(book) {
    openModal('Edit Book', `
        <form id="edit-book-form">
            <div class="form-group">
                <label for="edit-book-title">Title</label>
                <input type="text" id="edit-book-title" required value="${escapeHtml(book.title)}">
            </div>
            <div class="form-group">
                <label for="edit-book-author">Author</label>
                <input type="text" id="edit-book-author" required value="${escapeHtml(book.author)}">
            </div>
            <div class="form-group">
                <label for="edit-book-year">Year</label>
                <input type="number" id="edit-book-year" required min="1000" value="${escapeHtml(String(book.year))}">
            </div>
            <div class="form-group">
                <label for="edit-book-genre">Genre</label>
                <input type="text" id="edit-book-genre" value="${escapeHtml(book.genre || '')}">
            </div>
            <div class="form-group">
                <label for="edit-book-copies">Total Copies</label>
                <input type="number" id="edit-book-copies" required min="1" value="${escapeHtml(String(book.totalCopies))}">
            </div>
            <button type="submit" class="btn btn-primary" style="width:100%">Update Book</button>
        </form>
    `);
    document.getElementById('edit-book-form').addEventListener('submit', async (e) => {
        e.preventDefault();
        try {
            await api(`/books/${book.id}`, {
                method: 'PUT',
                body: JSON.stringify({
                    title: document.getElementById('edit-book-title').value,
                    author: document.getElementById('edit-book-author').value,
                    isbn: book.isbn,
                    year: parseInt(document.getElementById('edit-book-year').value),
                    genre: document.getElementById('edit-book-genre').value,
                    totalCopies: parseInt(document.getElementById('edit-book-copies').value),
                }),
            });
            closeModal();
            showToast('Book updated successfully!');
            loadBooks();
        } catch (err) {
            showToast(err.message, 'error');
        }
    });
}

function showAddBookForm() {
    openModal('Add New Book', `
        <form id="add-book-form">
            <div class="form-group">
                <label for="book-title">Title</label>
                <input type="text" id="book-title" required>
            </div>
            <div class="form-group">
                <label for="book-author">Author</label>
                <input type="text" id="book-author" required>
            </div>
            <div class="form-group">
                <label for="book-isbn">ISBN</label>
                <input type="text" id="book-isbn" required placeholder="e.g. 978-3-16-148410-0">
            </div>
            <div class="form-group">
                <label for="book-year">Year</label>
                <input type="number" id="book-year" required min="1000" max="${new Date().getFullYear()}">
            </div>
            <div class="form-group">
                <label for="book-genre">Genre</label>
                <input type="text" id="book-genre">
            </div>
            <div class="form-group">
                <label for="book-copies">Total Copies</label>
                <input type="number" id="book-copies" required min="1" value="1">
            </div>
            <button type="submit" class="btn btn-primary" style="width:100%">Add Book</button>
        </form>
    `);
    document.getElementById('add-book-form').addEventListener('submit', async (e) => {
        e.preventDefault();
        try {
            await api('/books', {
                method: 'POST',
                body: JSON.stringify({
                    title: document.getElementById('book-title').value,
                    author: document.getElementById('book-author').value,
                    isbn: document.getElementById('book-isbn').value,
                    year: parseInt(document.getElementById('book-year').value),
                    genre: document.getElementById('book-genre').value,
                    totalCopies: parseInt(document.getElementById('book-copies').value),
                }),
            });
            closeModal();
            showToast('Book added successfully!');
            loadBooks();
        } catch (err) {
            showToast(err.message, 'error');
        }
    });
}

document.getElementById('btn-add-book').addEventListener('click', showAddBookForm);
document.getElementById('btn-search-books').addEventListener('click', searchBooks);
document.getElementById('btn-show-available').addEventListener('click', loadAvailableBooks);
document.getElementById('btn-show-all-books').addEventListener('click', loadBooks);
document.getElementById('book-search').addEventListener('keydown', (e) => {
    if (e.key === 'Enter') searchBooks();
});
