const { expect } = require('@playwright/test');

class AuthPage {
  constructor(page) {
    this.page = page;
    this.logo = page.locator('.auth-logo');
    this.guestToggleBtn = page.locator('button.guest-toggle');
    this.guestNickInput = page.locator('#guest-nick');
    this.loginIdInput = page.locator('#login-id');
    this.loginPassInput = page.locator('#login-pass');
    this.regNameInput = page.locator('#reg-name');
    this.regEmailInput = page.locator('#reg-email');
    this.regPassInput = page.locator('#reg-pass');
    this.submitBtn = page.locator('button.auth-submit');
    this.errorBanner = page.locator('.qz-error-banner');
    this.switchToRegisterBtn = page.getByRole('button', { name: /Создать аккаунт|Зарегистрироваться/i });
  }

  async goto() {
    await this.page.goto('/login');
    await expect(this.logo).toBeVisible();
  }

  async loginAsGuest(nickname) {
    await this.guestToggleBtn.click();
    await expect(this.guestNickInput).toBeVisible();
    await this.guestNickInput.fill(nickname);
    await this.submitBtn.click();
    await this.page.waitForURL('**/rooms');
  }

  async login(identifier, password) {
    await expect(this.loginIdInput).toBeVisible();
    await this.loginIdInput.fill(identifier);
    await this.loginPassInput.fill(password);
    await this.submitBtn.click();
  }

  async expectErrorVisible() {
    await expect(this.errorBanner).toBeVisible();
  }
}

module.exports = { AuthPage };
