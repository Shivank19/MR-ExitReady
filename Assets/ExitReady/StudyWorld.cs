using System.Collections.Generic;
using UnityEngine;

namespace ExitReady
{
    sealed partial class StudyWorld
    {
        readonly Scenario scenario;
        readonly GameObject root, props, startMark;
        readonly bool headset;
        readonly Material floor, wall, trim, amber, red, green, dark;
        readonly List<Material> materials = new();
        readonly Dictionary<Collider, string> targets = new();
        readonly AudioSource audio;
        readonly Material litTemplate, unlitTemplate;
        GameObject fire, blockage, alarm, extinguisher;
        Light glow;
        AudioClip tone;

        public Dictionary<string, Vector3> DesktopPositions { get; }

        public StudyWorld(Scenario scenario, Transform owner, bool headset)
        {
            this.scenario = scenario;
            this.headset = headset;
            DesktopPositions = scenario.DesktopPositions();
            litTemplate = Resources.Load<Material>("StudyLit");
            unlitTemplate = Resources.Load<Material>("StudyUnlit");
            root = new GameObject("ExitReady environment");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, owner.gameObject.scene);
            props = new GameObject("Scenario props");
            props.transform.SetParent(root.transform);
            floor = Surface("Slate concrete", 0x344653);
            wall = Surface("Painted concrete", 0xA4B4B9);
            trim = Surface("Dark steel", 0x304856);
            dark = Surface("Charcoal", 0x17262F);
            amber = Surface("Safety amber", 0xECB45C, true);
            red = Surface("Alarm red", 0xD64032, true);
            green = Surface("Exit green", 0x32D6A1, true);
            audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.volume = .2f;
            if (!headset) BuildDesktop();
            startMark = Sign("START", root.transform, Vector3.zero, 0, green, .65f);
            startMark.SetActive(false);
        }

        Material Surface(string name, uint rgb, bool glowing = false)
        {
            var color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            var material = new Material(glowing ? unlitTemplate : litTemplate)
            {
                name = name, color = color
            };
            materials.Add(material);
            return material;
        }

        static GameObject Primitive(string name, PrimitiveType type, Transform parent, Vector3 position,
            Vector3 size, Material material, bool solid)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.SetLocalPositionAndRotation(position, Quaternion.identity);
            obj.transform.localScale = size;
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            obj.GetComponent<Collider>().enabled = solid;
            return obj;
        }

        static GameObject Box(string name, Transform parent, Vector3 point, Vector3 size, Material material,
            bool solid = false) => Primitive(name, PrimitiveType.Cube, parent, point, size, material, solid);

        void Wall(float x, float z, float width, float depth)
        {
            Box("Wall", root.transform, new(x, 1.48f, z), new(width, 3, depth), wall, true);
            Box("Baseboard", root.transform, new(x, .08f, z), new(width + .03f, .16f, depth + .03f), trim);
        }

        void BuildDesktop()
        {
            Box("Concrete floor", root.transform, new(0, -.15f, 0), new(18, .3f, 6), floor, true);
            Box("Ceiling", root.transform, new(0, 3.08f, 0), new(18, .15f, 6), trim);
            Wall(0, -3, 18.15f, .18f);
            Wall(0, 3, 18.15f, .18f);
            Wall(-9, 0, .18f, 6);
            Wall(9, 0, .18f, 6);
            Wall(-3, -1.95f, .18f, 2.1f);
            Wall(-3, 1.95f, .18f, 2.1f);
            Wall(3, 0, .18f, 2.1f);
            Wall(3, 2.8f, .18f, .4f);
            Wall(3, -2.8f, .18f, .4f);
            foreach (Vector3 door in new Vector3[] {new(-3, 0, 0), new(3, 0, 1.8f), new(3, 0, -1.8f)})
            {
                Box("Door lintel", root.transform, door + Vector3.up * 2.67f, new(.33f, .66f, 1.86f), trim, true);
                Box("Threshold", root.transform, door + Vector3.up * .008f, new(.42f, .018f, 1.46f), trim);
            }
            Box("Blocked door", root.transform, new(3.07f, 1.14f, 1.8f), new(.16f, 2.28f, 1.45f), dark, true);
            Sign("ROOM A", root.transform, new(-4.1f, 2.55f, 0), 90, trim, 1.1f);
            Sign("ROOM B", root.transform, new(2.87f, 2.55f, -1.8f), 90, trim, 1.1f);
            for (int x = -8; x <= 8; x += 2)
            {
                Box("Linear ceiling light", root.transform, new(x, 2.98f, 0), new(1.15f, .03f, .18f), amber);
                var light = new GameObject("Interior fill", typeof(Light));
                light.transform.SetParent(root.transform);
                light.transform.position = new(x, 2.75f, 0);
                var fill = light.GetComponent<Light>();
                fill.type = LightType.Point;
                fill.color = new Color(.77f, .88f, 1);
                fill.range = 5.2f;
                fill.intensity = 2;
            }
            for (int x = -8; x < 9; x++)
                Box("Concrete joint", root.transform, new(x, .001f, 0), new(.018f, .008f, 5.95f), trim);
            Box("Bench", root.transform, new(-7.1f, .42f, 2.51f), new(2.5f, .18f, .62f), trim, true);
            Box("Storage cabinet", root.transform, new(6.9f, .84f, 2.5f), new(2.1f, 1.68f, .65f), trim, true);
        }

        public static string DesktopRoom(Vector3 pos) => pos.x < -3 ? "Room A" : pos.x > 3 ? "Room B" : "Hall";

        public void ShowStart(Vector3? point)
        {
            startMark.SetActive(point.HasValue);
            if (point.HasValue) startMark.transform.position = point.Value + Vector3.up * .23f;
        }

        public void Prepare(IReadOnlyDictionary<string, Vector3> points)
        {
            ClearEffects();
            ShowStart(null);
            foreach (Transform child in props.transform)
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
            targets.Clear();
            props.SetActive(true);
            float yaw = headset ? Vector3.SignedAngle(Vector3.back,
                Vector3.ProjectOnPlane(points[scenario.start] - points[scenario.exit], Vector3.up), Vector3.up) : 90;
            var exit = exitPoint = points[scenario.exit];
            if (ActiveDrill!=Drill.Doors) Sign("EXIT", props.transform, exit + new Vector3(0, 2.15f, 0), yaw, green, 1.12f);

            var alarmPoint = headset ? points["alarm_prop"] + Vector3.up * 1.35f :
                points[scenario.alarm] + new Vector3(0, 1.38f, 2.48f);
            alarm = new GameObject("Manual pull station");
            alarm.transform.SetParent(props.transform,false);
            alarm.transform.position=alarmPoint;
            alarm.AddComponent<BoxCollider>().size=new(.125f,.17f,.09f);
            var approach = Vector3.ProjectOnPlane(alarmPoint - points[AutoCourse ? scenario.start : scenario.alarm], Vector3.up);
            if (approach.sqrMagnitude < .01f)
                approach = Vector3.ProjectOnPlane(alarmPoint - points[scenario.start], Vector3.up);
            if (approach.sqrMagnitude > .001f) alarm.transform.rotation = Quaternion.LookRotation(approach);
            targets.Add(alarm.GetComponent<Collider>(), "alarm");
            AssembleStation();

            // Grip sits 21 cm above the centre of the normalized 58 cm model.
            var extinguisherPoint = headset ? points["extinguisher_prop"] + Vector3.up * .50f :
                points[scenario.extinguisher] + new Vector3(-.42f, .50f, -.74f);
            CreateEquipment(extinguisherPoint, yaw);

            fire = new GameObject("Fire and smoke");
            fire.transform.SetParent(props.transform);
            fire.transform.position = points[FireNode] + (headset ? Vector3.zero : new Vector3(-.45f, 0, 0));
            if (CustomFire.HasValue)
                fire.transform.position=new Vector3(CustomFire.Value.x,points[scenario.fire].y,CustomFire.Value.z);
            blockage = Sign("BLOCKED", props.transform, fire.transform.position + Vector3.up * 1.9f, yaw, red, 1.0f);
            blockage.SetActive(false);
            var fireTarget = fire.AddComponent<BoxCollider>();
            fireTarget.center = new Vector3(0, .58f, 0);
            fireTarget.size = new Vector3(.9f, 1.16f, .9f);
            fireTarget.isTrigger = true;
            targets.Add(fireTarget, "fire");
            flames = AddParticles("Flames", fire.transform, true, headset);
            plume = AddParticles("Smoke", fire.transform, false, headset);
            SetupSound();
            glow = new GameObject("Fire glow", typeof(Light)).GetComponent<Light>();
            glow.transform.SetParent(fire.transform, false);
            glow.transform.localPosition = Vector3.up * .45f;
            glow.type = LightType.Point;
            glow.color = new Color(1, .29f, .06f);
            glow.range = 3;
            DressDrill(points);
            fire.SetActive(false);
        }

        ParticleSystem AddParticles(string name, Transform parent, bool flame, bool isHeadset)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = Vector3.up * (flame ? .11f : .55f);
            var particles = obj.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.useAutoRandomSeed = false;
            particles.randomSeed = flame ? 147u : 145u;
            var main = particles.main;
            main.startLifetime = flame ? new(.44f,.96f) : new(1.65f,2.6f);
            main.startSpeed = flame ? new(.7f, 1.55f) : new(.45f, .75f);
            main.startSize = flame ? new(.23f, .53f) : new(.42f, .79f);
            main.startRotation = flame ? new(-.18f, .18f) : new(-3.14f, 3.14f);
            main.gravityModifier = 0;
            main.maxParticles = flame ? 88 : 44;
            main.startColor = flame ? new(new Color(1, .26f, .025f, .8f), new Color(1, .86f, .23f, .96f)) :
                new(new Color(.12f,.13f,.15f,.56f), new Color(.41f,.42f,.44f,.46f));
            var emission = particles.emission;
            emission.rateOverTime = flame ? 65 : 11;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = flame ? .44f : .36f;
            shape.angle = flame ? 19 : 26;
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] {new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1)},
                new[] {new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(0, 1)});
            fade.color = gradient;
            obj.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            ApplyPack(particles, flame ? "MediumFlame01" : "SmokeLight", flame ? 10 : 5);
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, flame ? 1 : .48f, 1, flame ? .32f : 1.6f));
            return particles;
        }

        readonly Dictionary<string,Material> effects = new();

        void ApplyPack(ParticleSystem system, string material, int tiles)
        {
            if (!effects.TryGetValue(material, out var fx))
            {
                var pack = Resources.Load<Material>("PackFX/" + material);
                fx = new Material(Resources.Load<Shader>("StudyParticle"));
                fx.SetTexture("_MainTex", pack.GetTexture("_BaseMap"));
                fx.SetFloat("_Tiles",tiles);
                fx.SetFloat("_Flame",material=="MediumFlame01" ? 1 : 0);
                effects.Add(material,fx);
                materials.Add(fx);
            }
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = fx;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.enabled = true;
            var main = system.main;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var sheet = system.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = sheet.numTilesY = tiles;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0,0,1,.999f));
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream> {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV });
        }

        static GameObject Sign(string text, Transform parent, Vector3 position, float yaw, Material material, float width)
        {
            var panel = Box(text, parent, position, Vector3.one, material);
            panel.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var canvas = new GameObject("Sign text");
            canvas.transform.SetParent(panel.transform, false);
            Label(text, canvas.transform, new Vector3(0, 0, -.026f), text, width / (text.Length * .66f),
                text == "EXIT" || text == "START" ? new Color(.04f, .14f, .13f) : Color.white);
            var background = Box("Sign backing", panel.transform, Vector3.zero, new(width, .25f, .045f), material);
            if (text.Length <= 5) background.transform.localScale = new Vector3(width, .34f, .045f);
            panel.GetComponent<MeshRenderer>().enabled = false;
            return panel;
        }

        public static TextMesh Label(string name, Transform parent, Vector3 localPosition, string text, float size, Color color)
        {
            var obj = new GameObject(name, typeof(TextMesh));
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPosition;
            var label = obj.GetComponent<TextMesh>();
            label.text = text;
            label.fontSize = 64;
            label.characterSize = size / 6.4f;
            label.fontStyle = FontStyle.Bold;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = color;
            return label;
        }

        public string ActionTarget(Ray ray)
        {
            // Only actionable targets compete for the free hand, even while the tank crosses the ray.
            float nearest=2.4f;
            string result="";
            foreach (var pair in targets)
            {
                if (pair.Value=="extinguisher" || pair.Value=="fire" || !pair.Key.enabled ||
                    !pair.Key.gameObject.activeInHierarchy) continue;
                if (pair.Key.Raycast(ray,out var hit,nearest))
                {
                    result=pair.Value;
                    nearest=hit.distance;
                }
            }
            return result;
        }

        public string Target(Ray ray)
        {
            return Physics.Raycast(ray, out var hit, 2.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide) &&
                targets.TryGetValue(hit.collider, out var target) ? target : "";
        }

        public void SetFire(bool on)
        {
            if (fire) fire.SetActive(on);
        }

        public void StartHazard()
        {
            SetFire(true);
            blockage.SetActive(ActiveDrill!=Drill.Smoke && !CustomFire.HasValue);
            if (detourSign) detourSign.SetActive(true);
            PlanSpread();
            flames.Play(); plume.Play();
            crackle.Play();
        }


        public void ActivateAlarm()
        {
            stationFace.sharedMaterial=green;
            indicator.sharedMaterial=green;
            lever.localRotation=Quaternion.Euler(40,0,0);
            legend.text="ACTIVE";
            siren.Play();
            if (!tone)
            {
                const int rate = 22050;
                var samples = new float[rate];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / rate;
                    float pulse = t % .33f;
                    float envelope = Mathf.Clamp01(pulse * 85) * Mathf.Clamp01((.18f - pulse) * 60);
                    samples[i] = Mathf.Sin(t * 720 * 2 * Mathf.PI) * envelope;
                }
                tone = AudioClip.Create("Virtual alarm acknowledgement", rate, 1, rate, false);
                tone.SetData(samples, 0);
            }
            audio.PlayOneShot(tone);
        }


        public void ClearEffects()
        {
            SetFire(false);
            if (audio) audio.Stop();
            if (siren) siren.Stop();
            if (crackle) crackle.Stop();
            if (hiss) hiss.Stop();
            if (props) props.SetActive(false);
        }

        public void Dispose()
        {
            Object.Destroy(root);
            if (housing) Object.Destroy(housing);
            foreach (var material in materials) Object.Destroy(material);
            if (tone) Object.Destroy(tone);
            foreach (var clip in sounds) Object.Destroy(clip);
        }
    }
}
