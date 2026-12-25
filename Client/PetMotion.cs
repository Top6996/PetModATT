using System;

namespace PetModATT.Client
{
    // Speed matching without Unity calls: the pet follows the player's velocity at a slightly slower pace, then steers towards its place.
    internal sealed class PetMotion
    {
        public const float MovingSpeed = .3f;
        private const float TeleportSpeed = 25;
        private float lastX, lastZ;
        private bool seen;

        // Pets run a little slower than the player, so 20 becomes 18.
        public const float Pace = .9f;
        private float recent;

        public float VelocityX { get; private set; }
        public float VelocityZ { get; private set; }
        public float Speed => (float)Math.Sqrt(VelocityX * VelocityX + VelocityZ * VelocityZ);
        public float PetX { get; private set; }
        public float PetZ { get; private set; }
        public float PetSpeed { get; private set; }

        public void Reset()
        {
            seen = false;
            VelocityX = VelocityZ = recent = 0;
            StopPet();
        }

        public void StopPet() => PetX = PetZ = PetSpeed = 0;

        public void Observe(float x, float z, float dt)
        {
            if (seen && dt > .0001f)
            {
                float vx = (x - lastX) / dt, vz = (z - lastZ) / dt;
                if (vx * vx + vz * vz < TeleportSpeed * TeleportSpeed)
                {
                    float follow = 1 - (float)Math.Exp(-dt / .12f);
                    VelocityX += (vx - VelocityX) * follow;
                    VelocityZ += (vz - VelocityZ) * follow;
                }
            }
            recent = Math.Max(Speed, recent * (float)Math.Exp(-dt / 1.5f));
            seen = true;
            lastX = x;
            lastZ = z;
        }

        public void Steer(float toX, float toZ, bool following, bool hold, float dt)
        {
            float distance = (float)Math.Sqrt(toX * toX + toZ * toZ);
            float wantX = 0, wantZ = 0;
            if (!hold && (following || distance > (PetSpeed > .05f ? .06f : .25f)))
            {
                float limit = Math.Min(5.5f, .95f + Math.Max(0, distance - 1) * 1.6f);
                float correction = Math.Min(distance * 2.4f, following ? 1.2f + Speed : limit);
                if (distance > .001f)
                {
                    wantX = toX / distance * correction;
                    wantZ = toZ / distance * correction;
                }
                if (following)
                {
                    wantX += VelocityX;
                    wantZ += VelocityZ;
                    // Trail at 90%. About four metres behind (more at high speed), match the player instead of getting lost.
                    float leash = Math.Max(3.5f, Speed * .8f);
                    float gap = Math.Clamp((distance - leash) / 1.5f, 0, 1.6f);
                    float cap = Math.Max(Speed * (Pace + (1 - Pace) * gap), recent > Speed * 1.4f ? recent * Pace : 0);
                    if (distance > leash + 2.5f) cap = Math.Max(cap, Speed + 2);
                    float want = (float)Math.Sqrt(wantX * wantX + wantZ * wantZ);
                    if (want > cap)
                    {
                        wantX *= cap / want;
                        wantZ *= cap / want;
                    }
                }
            }
            float ease = 1 - (float)Math.Exp(-dt / .07f);
            PetX += (wantX - PetX) * ease;
            PetZ += (wantZ - PetZ) * ease;
        }

        public void Moved(float x, float z, float dt)
        {
            PetX = x;
            PetZ = z;
            float speed = (float)Math.Sqrt(x * x + z * z);
            PetSpeed += (speed - PetSpeed) * (1 - (float)Math.Exp(-dt / .08f));
        }
    }
}
