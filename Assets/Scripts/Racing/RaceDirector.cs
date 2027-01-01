using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Slipstream
{
    // Both courses run along +Z. A gate can only advance the next expected index.
    [RequireComponent(typeof(RaceDisplay))]
    public sealed class RaceDirector : MonoBehaviour
    {
        public enum Phase { Ready, Racing, Paused, Results }
        public Phase State { get; private set; }
        public float Elapsed { get; private set; }
        public float Countdown { get; private set; }
        public int Winner { get; private set; }
        public int GateCount => gates.Length - 1;
        public int LapCount => laps;
        public string TrackName => gameObject.scene.name == "AzureShift" ? "CANOPY RUN" : "RED MESA RUN";
        [SerializeField, Min(1)] int laps = 1;

        public sealed class Driver
        {
            public Racer Car;
            public Vector3 Grid;
            public int Next, LapsDone;
            public float MessageUntil;
            public string Message;
        }

        public readonly Driver[] Drivers = new Driver[2];
        RaceGate[] gates;
        Phase beforePause;

        void Start()
        {
            Shader.SetGlobalFloat("_Sunset", gameObject.scene.name == "EmberStation" ? 1f : 0f);
            Time.timeScale = 1;
            AudioListener.pause = false;
            var cars = FindObjectsOfType<Racer>();
            Array.Sort(cars, (a,b) => a.player.CompareTo(b.player));
            gates = FindObjectsOfType<RaceGate>();
            Array.Sort(gates, (a,b) => a.transform.position.z.CompareTo(b.transform.position.z));
            if (cars.Length != 2 || cars[0].player != 1 || cars[1].player != 2 ||
                gates.Length < 2 || !gates[gates.Length - 1].finish)
                throw new InvalidOperationException("Check the two players, checkpoints and finish in this scene.");
            foreach (var gate in gates) gate.Race = this;

            for (int i = 0; i < 2; ++i)
            {
                var car = cars[i];
                Drivers[i] = new Driver { Car = car, Grid = car.transform.position };
                car.CanDrive = false;
                car.RecoveryRequested += Recover;
                car.ResetAt(car.transform.position, Quaternion.identity);
            }
            Countdown = 3f;
        }

        void LateUpdate()
        {
            if (Drivers[0] == null) return;
            Shader.SetGlobalVector("_P1World", Drivers[0].Car.transform.position);
            Shader.SetGlobalVector("_P2World", Drivers[1].Car.transform.position);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape) && State != Phase.Results)
            {
                TogglePause();
                return;
            }
            if (State == Phase.Ready)
            {
                Countdown -= Time.deltaTime;
                if (Countdown > 0f) return;
                State = Phase.Racing;
                foreach (var d in Drivers) d.Car.CanDrive = true;
            }
        }

        void FixedUpdate()
        {
            if (State == Phase.Racing) Elapsed += Time.fixedDeltaTime;
        }

        public void Cross(Racer car, RaceGate gate)
        {
            if (State != Phase.Racing) return;
            var d = Drivers[car.player-1];
            if (gate != gates[d.Next])
            {
                if (gate.transform.position.z > gates[d.Next].transform.position.z)
                    Recover(car);
                return;
            }
            if (!gate.finish)
            {
                d.Next++;
                Announce(d, "CHECKPOINT  " + d.Next + " / " + GateCount);
                return;
            }
            if (++d.LapsDone < laps)
            {
                d.Next = 0;
                car.ResetAt(d.Grid, Quaternion.identity);
                Announce(d, "LAP  " + (d.LapsDone + 1));
                return;
            }
            Winner = car.player;
            State = Phase.Results;
            foreach (var driver in Drivers) driver.Car.CanDrive = false;
            Freeze(true);
        }

        void Recover(Racer car)
        {
            if (State != Phase.Racing) return;
            var d = Drivers[car.player-1];
            var checkpoint = d.Next == 0 ? null : gates[d.Next-1];
            if (checkpoint) car.ResetAt(checkpoint.GridSlot(car.player), checkpoint.transform.rotation, 18f);
            else car.ResetAt(d.Grid, Quaternion.identity);
            Announce(d, checkpoint ? "BACK AT CHECKPOINT  " + d.Next : "BACK ON THE GRID");
        }

        void Announce(Driver d, string message)
        {
            d.Message = message;
            d.MessageUntil = Elapsed + 1.15f;
        }

        public float Progress(Driver d)
        {
            float z = d.Car.transform.position.z;
            float end = gates[gates.Length - 1].transform.position.z;
            return Mathf.Clamp01((d.LapsDone + Mathf.InverseLerp(d.Grid.z, end, z)) / laps);
        }

        public bool Leads(int i)
        {
            var a = Drivers[i]; var b = Drivers[1-i];
            if (a.LapsDone != b.LapsDone) return a.LapsDone > b.LapsDone;
            if (a.Next != b.Next) return a.Next > b.Next;
            float delta = a.Car.transform.position.z - b.Car.transform.position.z;
            return delta > 0 || (delta == 0 && i == 0);
        }

        public void TogglePause()
        {
            if (State == Phase.Results) return;
            if (State == Phase.Paused) State = beforePause;
            else { beforePause = State; State = Phase.Paused; }
            Freeze(State == Phase.Paused);
        }

        static void Freeze(bool freeze)
        {
            Time.timeScale = freeze ? 0 : 1;
            AudioListener.pause = freeze;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && Drivers[0] != null && (State == Phase.Ready || State == Phase.Racing)) TogglePause();
        }

        public void Load(int index)
        {
            Freeze(false);
            SceneManager.LoadScene(index);
        }

        void OnDestroy()
        {
            Freeze(false);
            foreach (var d in Drivers)
                if (d != null && d.Car) d.Car.RecoveryRequested -= Recover;
        }
    }
}
