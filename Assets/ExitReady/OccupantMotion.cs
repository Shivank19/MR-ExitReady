using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ExitReady
{
    public sealed class OccupantMotion : MonoBehaviour
    {
        PlayableGraph graph;
        AnimationMixerPlayable mix;
        Vector3 last;
        float walk;

        static AnimationClip Clip(string name) =>
            System.Array.Find(Resources.LoadAll<AnimationClip>("Models/"+name),c=>!c.name.StartsWith("__"));

        void OnEnable()
        {
            var animator=GetComponentInChildren<Animator>(true);
            var idle=Clip("Stand--Idle.anim");
            var moving=Clip("Locomotion--Walk_N.anim");
            if(!animator || !idle || !moving) return;
            animator.enabled=true;
            animator.applyRootMotion=false;
            last=transform.parent.position;
            graph=PlayableGraph.Create("Occupant locomotion");
            mix=AnimationMixerPlayable.Create(graph,2);
            mix.ConnectInput(0,AnimationClipPlayable.Create(graph,idle),0,1);
            mix.ConnectInput(1,AnimationClipPlayable.Create(graph,moving),0,0);
            AnimationPlayableOutput.Create(graph,"Body",animator).SetSourcePlayable(mix);
            graph.Play();
        }

        void LateUpdate()
        {
            if(!graph.IsValid()) return;
            var pos=transform.parent.position;
            walk=Mathf.MoveTowards(walk,(pos-last).sqrMagnitude>1e-7f ? 1 : 0,Time.deltaTime*7);
            last=pos;
            mix.SetInputWeight(0,1-walk);
            mix.SetInputWeight(1,walk);
        }

        void OnDisable() { if(graph.IsValid()) graph.Destroy(); }

#if UNITY_EDITOR
        public static void Verify()
        {
            var person=Resources.Load<GameObject>("Models/Survivalist (1)");
            var tank=Resources.Load<GameObject>("Models/Fire Extinguisher");
            var anim=person.GetComponentInChildren<Animator>(true);
            if(!anim || !anim.avatar || !anim.avatar.isHuman || !Clip("Stand--Idle.anim") ||
                !Clip("Locomotion--Walk_N.anim") || !tank.GetComponentInChildren<MeshRenderer>() ||
                !Resources.Load<Texture2D>("Models/Fire Extinguisher Albedo"))
                throw new System.Exception("Missing model or animation");
            Debug.Log("ExitReady model checks passed.");
        }
#endif
    }
}
