const { expect } = require('@playwright/test');

class RoomsPage {
  constructor(page) {
    this.page = page;
    this.logo = page.locator('.rooms-brand');
    this.heading = page.locator('.rooms-title');
    this.createRoomBtn = page.locator('header button', { hasText: '+ Создать комнату' });
    this.refreshBtn = page.getByRole('button', { name: /Обновить/i });
    this.codeInput = page.locator('input.code-join-input');
    this.themeToggleBtn = page.locator('header button[title="Переключить тему"]');
    this.profilePill = page.locator('button.player-pill');
    this.logoutBtn = page.locator('header button', { hasText: 'Выйти' });
    this.modalTitle = page.locator('.modal-card, .qz-modal, [role="dialog"]').getByText('Новая комната');
    this.roomNameInput = page.locator('.modal-card input[type="text"], .qz-modal input[type="text"]').first();
    this.createAndEnterBtn = page.getByRole('button', { name: 'Создать и войти' });
  }

  async waitForLoaded() {
    await expect(this.heading).toBeVisible();
    await expect(this.createRoomBtn).toBeVisible();
  }

  async createRoom(title) {
    await this.createRoomBtn.click();
    await expect(this.createAndEnterBtn).toBeVisible();
    const titleInput = this.page.locator('input.qz-input').first();
    await expect(titleInput).toBeVisible();
    await titleInput.fill(title);
    await this.createAndEnterBtn.click();
    await this.page.waitForURL('**/room/**');
  }

  async goToProfile() {
    await this.profilePill.click();
    await this.page.waitForURL('**/profile');
  }

  async toggleTheme() {
    const before = await this.themeToggleBtn.textContent();
    await this.themeToggleBtn.click();
    await expect(this.themeToggleBtn).not.toHaveText(before || '');
  }

  async deleteRoomByTitle(title) {
    const row = this.page.locator('.room-row-wrap', { hasText: title });
    await expect(row).toBeVisible();
    const deleteBtn = row.locator('button', { hasText: '✕' });
    await deleteBtn.click();
    await expect(row).toBeHidden();
  }

  async logout() {
    await this.logoutBtn.click();
    await this.page.waitForURL('**/login');
  }
}

module.exports = { RoomsPage };
