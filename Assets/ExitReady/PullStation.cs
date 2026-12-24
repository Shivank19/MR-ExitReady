using System.Collections.Generic;
using UnityEngine;

namespace ExitReady
{
    sealed partial class StudyWorld
    {
        Mesh housing;
        MeshRenderer stationFace, indicator;
        Material enamel, ivory, metal;
        Transform lever;
        TextMesh legend;

        // Rounded, beveled shells in metres, with the front facing local -Z.
        static Mesh StationShell()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            const int count=24;
            for(int layer=0;layer<3;layer++)
            {
                float radius=layer==2 ? .006f : .011f;
                float z=layer==0 ? .022f : layer==1 ? -.018f : -.023f;
                for(int i=0;i<count;i++)
                {
                    int corner=i/6;
                    float angle=(90*corner+18*(i%6))*Mathf.Deg2Rad;
                    vertices.Add(new Vector3((corner==0 || corner==3 ? .048f : -.048f)+radius*Mathf.Cos(angle),
                        (corner<2 ? .069f : -.069f)+radius*Mathf.Sin(angle),z));
                    int a=layer*count+i, b=layer*count+(i+1)%count;
                    if(layer>0) triangles.AddRange(new[]{a-count,a,b,b,b-count,a-count});
                    if(i>0 && i<count-1 && layer!=1)
                    {
                        if(layer==0) triangles.AddRange(new[]{0,a,b});
                        else triangles.AddRange(new[]{2*count,b,a});
                    }
                }
            }
            var mesh=new Mesh {name="Cast pull station"};
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        void AssembleStation()
        {
            if (!housing)
            {
                housing=StationShell();
                enamel=Surface("Painted crimson",0xBC1920);
                ivory=Surface("Ivory enamel",0xF5F0DB,true);
                metal=Surface("Brushed alloy",0xA6B0B5);
                metal.SetFloat("_Metallic",.68f);
            }
            var face=alarm.transform;
            face.gameObject.AddComponent<MeshFilter>().sharedMesh=housing;
            stationFace=face.gameObject.AddComponent<MeshRenderer>();
            stationFace.sharedMaterial=enamel;
            Box("Mounting gasket",face,new(0,0,.024f),new(.109f,.15f,.009f),dark);
            Box("Recess",face,new(0,-.009f,-.024f),new(.093f,.081f,.005f),dark);
            Label("Fire",face,new(0,.052f,-.0245f),"F I R E",.017f,Color.white);
            legend=Label("Status",face,new(0,-.061f,-.0245f),"PULL DOWN",.009f,Color.white);
            foreach(int side in new[]{-1,1})
            {
                foreach(int row in new[]{-1,1})
                {
                    var pt=new Vector3(.047f*side,.068f*row,-.024f);
                    Primitive("Fastener",PrimitiveType.Cylinder,face,pt,new(.006f,.001f,.006f),metal,false)
                        .transform.localRotation=Quaternion.Euler(90,0,0);
                    Box("Slot",face,pt-Vector3.forward*.0011f,new(.004f,.0007f,.0003f),dark);
                }
                Box("Hinge",face,new(.04f*side,.019f,-.031f),new(.009f,.018f,.014f),metal);
            }
            lever=new GameObject("Hinged pull handle").transform;
            lever.SetParent(face,false);
            lever.localPosition=new(0,.02f,-.032f);
            foreach(int side in new[]{-1,1})
                Box("Arm",lever,new(.03f*side,-.023f,0),new(.009f,.052f,.01f),red);
            Box("Grip",lever,new(0,-.047f,-.004f),new(.077f,.019f,.017f),ivory);
            Label("Pull",lever,new(0,-.047f,-.013f),"P U L L",.009f,new Color(.45f,.02f,.02f));
            Label("Direction",face,new(0,-.001f,-.027f),"▼",.018f,Color.white);
            indicator=Primitive("Status lamp",PrimitiveType.Sphere,face,new(0,.07f,-.024f),
                new(.008f,.008f,.005f),red,false).GetComponent<MeshRenderer>();
        }
    }
}
