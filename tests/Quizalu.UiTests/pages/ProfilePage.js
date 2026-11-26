const { expect } = require('@playwright/test');

class ProfilePage {
  constructor(page) {
    this.page = page;
    this.profileName = page.locator('.profile-name');
    this.leaderboardHeading = page.getByRole('heading', { name: 'Глобальный рейтинг' });
    this.historyHeading = page.getByRole('heading', { name: 'История матчей' });
    this.backToRoomsBtn = page.getByRole('button', { name: /К комнатам/i });
  }

  async waitForLoaded() {
    await expect(this.profileName).toBeVisible();
    await expect(this.leaderboardHeading).toBeVisible();
    await expect(this.historyHeading).toBeVisible();
  }

  async backToRooms() {
    await this.backToRoomsBtn.click();
    await this.page.waitForURL('**/rooms');
  }
}

module.exports = { ProfilePage };
