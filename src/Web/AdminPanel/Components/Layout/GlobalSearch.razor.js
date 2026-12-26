// <copyright file="GlobalSearch.razor.js" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

// Focuses the search box with Ctrl + K (or Cmd + K), wherever the focus is.
export function register(input) {
    const onKeyDown = event => {
        if ((event.ctrlKey || event.metaKey) && !event.altKey && !event.shiftKey && event.key.toLowerCase() === 'k') {
            event.preventDefault();
            input.focus();
            input.select();
        }
    };

    // The arrow keys select a result, so they shouldn't move the cursor to the start or end of the text.
    const onArrowKey = event => {
        if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
            event.preventDefault();
        }
    };

    document.addEventListener('keydown', onKeyDown);
    input.addEventListener('keydown', onArrowKey);
    return {
        showSelected: () => document.querySelector('#global-search-results [aria-selected=true]')?.scrollIntoView({ block: 'nearest' }),
        dispose: () => {
            document.removeEventListener('keydown', onKeyDown);
            input.removeEventListener('keydown', onArrowKey);
        }
    };
}
