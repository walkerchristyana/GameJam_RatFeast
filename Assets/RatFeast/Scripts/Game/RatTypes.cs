/*
ALGORITHM: RatTypes (the small data holders the game uses while a level is running)

1. All positions in these holders are in "game space": the same numbers the browser game used
   (x to the right, y up, z toward the camera). RatGame turns them into Unity positions only when it moves objects.
2. RBox is a block you can bump into or hide behind: its corners, whether it is solid, whether it blocks sight,
   whether the cat walks around it, and the object that shows it.
3. RZone is a flat area on the floor: crunchy, quiet, shadowy, a tight squeeze, a creaky chair, or a mousetrap.
4. RClimb is something Ruby can climb (a cord, cloth or curtain), with its bottom and top height.
5. RHide is a box, bag or cabinet to hide in, with the spot where Ruby comes back out.
6. RInter is anything Ruby can use with E: where it is, how close she must be, the words on the prompt,
   when it is allowed and what happens.
7. RHummer (fridges), RBench (spice benches), RTarget (paper targets), RPot (cooking pots), RCrumb (magic crumbs),
   RBall (yarn balls), RMasker (music that hides footsteps) and RMusic (where the music plays) are the props' extra jobs.
8. RModel holds the moving parts of a character model (body, head, legs, arms, tail, eyes) so they can be animated.
9. RNpc is a family member who talks and hands out tasks. RWatcher is the cat, the cardboard cat or a human who looks for Ruby.
10. RItem is an ingredient that can be carried. RStep is one task on the task list.
11. RParticle, RProjectile, RCloud and RLure are the sparkles, thrown blends, magic clouds and sweet trails.
*/
using System;
using System.Collections.Generic;
using UnityEngine;

public class RBox
{
    public float x0, y0, z0, x1, y1, z1;
    public bool solid = true;
    public bool sight = true;
    public bool cat = true;
    public bool wall;
    public Transform mesh;
    public string propId = "";
    public string tag = "";
}

public class RZone
{
    public string type = "";
    public float x0, z0, x1, z1;
    public float k = 1f;
    public float y0, y1 = 10f;
    public bool armed;
    public bool sprung;
    public string propId = "";
}

public class RClimb
{
    public float x0, z0, x1, z1, y0, top;
    public string propId = "";
}

public class RHide
{
    public Vector3 pos;
    public Vector3 exit;
    public string label = "Hide";
    public string propId = "";
    public bool cabinet;
}

public class RInter
{
    public Vector3 pos;
    public float r = 0.15f;
    public Func<string> label;
    public Func<bool> enabled;
    public Action act;
    public bool hold;
    public bool climbHint;
    public Action<float> holdTick;
    public string kind = "";
    public string propId = "";
}

public class RHummer
{
    public Vector3 pos;
    public bool on;
    public float t;
    public Transform mesh;
    public float baseX;
}

public class RBench
{
    public Vector3 top;
    public Vector3 front;
    public string propId = "";
}

public class RTarget
{
    public Vector3 pos;
    public Transform mesh;
    public string propId = "";
}

public class RPot
{
    public Vector3 pos;
    public Transform soup;
    public string propId = "";
}

public class RCrumb
{
    public Vector3 pos;
    public Transform g;
    public bool used;
}

public class RBall
{
    public Vector3 pos;
    public Vector3 v;
    public float r = 0.03f;
    public float cd;
    public float lastPlayer;
    public Transform g;
    public Vector3 spin;
}

public class RMasker
{
    public Vector3 pos;
    public float r;
}

public class RMusic
{
    public Vector3 pos;
    public float vol = 1f;
    public float r = 2f;
}

public class RModel
{
    public Transform g;
    public Transform body;
    public Transform head;
    public Transform tail;
    public Transform zzz;
    public Transform bell;
    public Transform board;
    public List<Transform> legs = new List<Transform>();
    public List<Transform> arms = new List<Transform>();
    public List<Transform> eyes = new List<Transform>();
    public float phase;
    public float ph;
    public string name = "";
    public Dictionary<Transform, Vector3> baseRot = new Dictionary<Transform, Vector3>();
    public bool hasBodyY;
    public float bodyY;
    public float headX;
    public float headY;
}

public class RHandIn
{
    public Func<bool> enabled;
    public Func<string> label;
    public Action act;
}

public class RNpc
{
    public string id = "";
    public string name = "";
    public RModel r;
    public Vector3 pos;
    public float yaw;
    public float talkT;
    public RHandIn handIn;
    public List<object> moves = new List<object>();
    public RBox box;
    public float hop;
}

public class RFx
{
    public float blind, cough, fire, wobble, sleep, deaf;
    public RLure lure;
}

public class RRoutePoint
{
    public Vector3 p;
    public float wait = 1.5f;
    public string act = "";
}

public class RDistract
{
    public float x, z, t;
    public RBall ball;
}

public class RWatcher
{
    public string id = "";
    public string kind = "cat";
    public bool human;
    public string label = "";
    public float yaw;
    public float meter;
    public int stage;
    public float seen;
    public bool heard;
    public bool smelt;
    public float grace;
    public bool asleep;
    public float range = 2.5f;
    public float fov = 1.6f;
    public float near = 0.3f;
    public float eyeY = 0.2f;
    public float eyeFwd = 0.1f;
    public float sens = 1f;
    public float walk = 0.33f;
    public int routeI;
    public int laps;
    public float waitT;
    public float napT;
    public bool napping;
    public bool goingToBed;
    public float pounceT = -1f;
    public Vector3 pounceFrom;
    public float stuckT;
    public float lastD = 9f;
    public float speed;
    public float phase;
    public RFx fx = new RFx();
    public Dictionary<string, float> fxMax = new Dictionary<string, float>();
    public float effT;
    public object def;
    public Vector3 pos;
    public Vector3 home;
    public Vector3 lastKnown;
    public List<RRoutePoint> route = new List<RRoutePoint>();
    public bool hasBed;
    public Vector3 bed;
    public bool hasBowl;
    public Vector3 bowl;
    public RModel model;
    public float baseYaw;
    public float sweep = 1f;
    public float sweepSpeed = 0.55f;
    public float sweepT;
    public List<object> resetTo;
    public Transform cone;
    public Material coneMat;
    public string anim = "";
    public bool batting;
    public RDistract distract;
    public bool detour;
    public float detourYaw;
    public float detourT;
    public string curAct = "";
    public float eatSnd;
    public float purrT;
    public int bellPh = -1;
    public Vector3 water;
    public bool hasWater;
    public float tiltX;
    public bool hasBodyY;
    public float bodyY;
    public float sitY;
}

public class RItem
{
    public string id = "";
    public string name = "";
    public float slow = 0.8f;
    public float viewScale = 0.45f;
    public bool carried;
    public bool stashed;
    public bool removed;
    public string trait = "";
    public bool optional;
    public Transform mesh;
    public Vector3 pos;
    public Vector3 origin;
    public int availableFrom;
}

public class RStep
{
    public string id = "";
    public string type = "";
    public object d;
    public string shortText = "";
    public string shortBase = "";
    public RNpc npcObj;
    public RItem itemObj;
    public RNpc toNpc;
    public object toProp;
    public List<string[]> lines = new List<string[]>();
    public List<string[]> reply = new List<string[]>();
    public string[] hint;
    public Func<Vector3?> at;
    public Func<bool> done;
    public Func<string> liveLabel;
    public Action onStart;
    public bool heard;
    public bool talked;
    public bool completed;
    public float progress;
    public string from = "";
    public string blend = "";
    public string bench = "";
    public string target = "";
    public string pot = "";
    public string key = "";
    public bool failOnCrunch;
    public List<object> resetTo;
    public string[] failSay;
}

public class RParticle
{
    public Transform s;
    public Vector3 v;
    public float life;
    public float max;
    public float size;
    public float grav;
}

public class RProjectile
{
    public Vector3 p;
    public Vector3 v;
    public Transform s;
    public float t;
    public string blend = "";
}

public class RCloud
{
    public Vector3 pos;
    public float r;
    public float t;
    public string blend = "";
    public HashSet<RWatcher> hit = new HashSet<RWatcher>();
}

public class RLure
{
    public Vector3 pos;
    public float t;
    public float r;
    public Color color;
}

public class RTip
{
    public Vector3 pos;
    public float r;
    public string text = "";
    public bool done;
}

public class RRipple
{
    public Transform m;
    public Material mat;
    public float t;
    public float r;
}

public class RPropAnim
{
    public string type = "";
    public string propId = "";
    public object prop;
    public Transform root;
    public Transform part;
    public Transform part2;
    public Transform part3;
    public Light light;
    public float baseIntensity;
    public RBox box;
    public RZone zone;
    public RHide hide;
    public bool flag;
    public float value;
}
