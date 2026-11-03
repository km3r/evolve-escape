namespace Evolve.Sim
{
    /// <summary>
    /// One player's input for one tick. Engines turn devices into this; the sim never reads devices.
    /// This is also what a netcode layer would send over the wire later.
    /// </summary>
    public struct PlayerInput
    {
        /// <summary>Left stick, length 0..1 (longer values are normalized).</summary>
        public float MoveX, MoveY;

        /// <summary>Right stick, length 0..1. Inside the deadzone counts as "idle".</summary>
        public float AimX, AimY;

        /// <summary>Button bit flags. Unused in the spike.</summary>
        public uint Buttons;

        public PlayerInput(float moveX, float moveY, float aimX, float aimY, uint buttons = 0)
        {
            MoveX = moveX; MoveY = moveY; AimX = aimX; AimY = aimY; Buttons = buttons;
        }
    }
}
