const { expect } = require('@playwright/test');

class GameRoomPage {
  constructor(page) {
    this.page = page;
    this.readyBtn = page.getByRole('button', { name: /Готов|Не готов/i });
    this.startBtn = page.getByRole('button', { name: 'Начать' });
    this.exitBtn = page.getByRole('button', { name: /Выйти/i }).first();
    this.confirmExitBtn = page.getByRole('button', { name: 'Выйти из комнаты' });
  }

  async waitForLobbyLoaded(expectedTitle) {
    await expect(this.page.locator('h1.lobby-title')).toContainText(expectedTitle);
    await expect(this.readyBtn).toBeVisible();
  }

  async toggleReady() {
    await this.readyBtn.click();
  }

  async exitToRooms() {
    await this.exitBtn.click();
    await expect(this.page.getByText('Выйти из комнаты?')).toBeVisible();
    await this.confirmExitBtn.click();
    await this.page.waitForURL('**/rooms');
  }
}

module.exports = { GameRoomPage };
