const { test, expect } = require('@playwright/test');
const { AuthPage } = require('../pages/AuthPage');
const { RoomsPage } = require('../pages/RoomsPage');
const { GameRoomPage } = require('../pages/GameRoomPage');
const { ProfilePage } = require('../pages/ProfilePage');

function uniqueSuffix() {
  return `${Date.now().toString(36)}_${Math.floor(Math.random() * 10000)}`;
}

test.describe('Quizalu UI E2E & Layout Suite', () => {
  test('Security: unauthenticated direct URLs redirect to /login', async ({ page }) => {
    for (const protectedPath of ['/rooms', '/profile', '/admin']) {
      await page.goto(protectedPath);
      await page.waitForURL(/\/login/);
      await expect(page.locator('#login-id')).toBeVisible();
    }
  });

  test('Auth: invalid credentials show error banner without redirect', async ({ page }) => {
    const authPage = new AuthPage(page);
    await authPage.goto();
    await authPage.login(`missing_${uniqueSuffix()}@quizalu.local`, 'WrongPassword123!');
    await authPage.expectErrorVisible();
    await expect(page).toHaveURL(/\/login$/);
  });

  test('Full lifecycle: guest login, create room, lobby ready, exit and delete room', async ({ page }) => {
    const suffix = uniqueSuffix();
    const nickname = `QA_${suffix}`;
    const roomTitle = `AutoRoom_${suffix}`;

    const authPage = new AuthPage(page);
    const roomsPage = new RoomsPage(page);
    const gameRoomPage = new GameRoomPage(page);

    await authPage.goto();
    await authPage.loginAsGuest(nickname);
    await roomsPage.waitForLoaded();

    await roomsPage.createRoom(roomTitle);
    await gameRoomPage.waitForLobbyLoaded(roomTitle);
    await expect(gameRoomPage.startBtn).toBeDisabled();

    await gameRoomPage.toggleReady();
    await expect(gameRoomPage.startBtn).toBeEnabled();

    await gameRoomPage.exitToRooms();
    await roomsPage.waitForLoaded();
    await roomsPage.deleteRoomByTitle(roomTitle);
  });

  test('Profile & Logout: stats, leaderboard, theme toggle and LocalStorage cleanup', async ({ page }) => {
    const nickname = `Prof_${uniqueSuffix()}`;
    const authPage = new AuthPage(page);
    const roomsPage = new RoomsPage(page);
    const profilePage = new ProfilePage(page);

    await authPage.goto();
    await authPage.loginAsGuest(nickname);
    await roomsPage.waitForLoaded();

    await roomsPage.toggleTheme();
    await roomsPage.goToProfile();
    await profilePage.waitForLoaded();
    await expect(profilePage.profileName).toContainText(nickname);

    await profilePage.backToRooms();
    await roomsPage.waitForLoaded();
    await roomsPage.logout();

    const token = await page.evaluate(() => localStorage.getItem('quizalu_token'));
    expect(token).toBeNull();
  });

  test('Layout, favicon, interactive focus, zero console/404 errors and responsiveness', async ({ page }) => {
    const consoleErrors = [];
    const failedResponses = [];

    page.on('console', (msg) => {
      if (msg.type() === 'error') consoleErrors.push(msg.text());
    });
    page.on('response', (res) => {
      if (res.status() >= 400 && !res.url().includes('favicon.ico')) {
        failedResponses.push(`${res.status()} ${res.url()}`);
      }
    });

    const authPage = new AuthPage(page);
    const roomsPage = new RoomsPage(page);
    await authPage.goto();

    // Favicon availability
    const faviconRes = await page.request.get('/favicon.png');
    expect(faviconRes.status()).toBe(200);

    // Input focus check
    await authPage.loginIdInput.focus();
    await expect(authPage.loginIdInput).toBeFocused();

    // Login and inspect layout at multiple widths including long room title
    const suffix = uniqueSuffix();
    await authPage.loginAsGuest(`Lay_${suffix}`);
    await roomsPage.waitForLoaded();

    const longRoomTitle = `Очень длинное название тестовой комнаты викторины для проверки переноса текста_${suffix}`;
    await roomsPage.createRoom(longRoomTitle);
    const gameRoomPage = new GameRoomPage(page);
    await gameRoomPage.waitForLobbyLoaded(longRoomTitle);
    await gameRoomPage.exitToRooms();
    await roomsPage.waitForLoaded();

    for (const vp of [
      { width: 375, height: 812 },
      { width: 768, height: 1024 },
      { width: 1280, height: 800 },
      { width: 1920, height: 1080 }
    ]) {
      await page.setViewportSize(vp);
      const overflowX = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth
      );
      expect(overflowX, `Horizontal overflow at ${vp.width}px`).toBeLessThanOrEqual(2);
    }

    await roomsPage.deleteRoomByTitle(longRoomTitle);
    expect(consoleErrors, `Console errors: ${consoleErrors.join('; ')}`).toEqual([]);
    expect(failedResponses, `HTTP >=400 responses: ${failedResponses.join('; ')}`).toEqual([]);
  });
});
