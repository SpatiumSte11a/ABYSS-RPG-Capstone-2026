namespace Abyss.UI
{
    // NPC 대화창·상점 창이 열려 있는 동안 플레이어 이동과 경로 미리보기를 잠시 끈다.
    // AbyssHUD의 입력 차단은 HUD 자신의 창만 알기 때문에, 별도 캔버스 창은 컴포넌트를 직접 끄고 닫을 때 다시 켠다.
    public static class PlayerInputLock
    {
        private static PlayerController lockedPlayer;

        public static bool IsLocked => lockedPlayer != null;

        public static void Lock(PlayerController player)
        {
            if (player == null || lockedPlayer == player)
                return;

            Unlock();
            lockedPlayer = player;
            player.CancelAutoMovement();
            SetInputEnabled(player, false);
        }

        public static void Unlock()
        {
            if (lockedPlayer != null)
                SetInputEnabled(lockedPlayer, true);

            lockedPlayer = null;
        }

        private static void SetInputEnabled(PlayerController player, bool enabled)
        {
            player.enabled = enabled;

            PathVisualizer pathVisualizer = player.GetComponent<PathVisualizer>();
            if (pathVisualizer != null)
                pathVisualizer.enabled = enabled;
        }
    }
}
