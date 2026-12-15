// Texture and skin bind-pose ray tracer for the compiled SkyTrio character assets.
// Orthographic camera, interpolated normals, soft occlusion, depth-tested alpha and rim lighting.
// Expects triangles in model space with sRGB albedo textures, writes straight RGBA8.
#include <algorithm>
#include <cmath>
#include <cstdlib>
#include <cstdint>
#include <vector>
#include <thread>
#include <atomic>
#include <cstdio>
#ifdef _WIN32
#include <fcntl.h>
#include <io.h>
#endif
using std::min; using std::max; using std::vector;
constexpr float pi=3.141592654f;
struct V {
    float x=0,y=0,z=0;
    float operator[](int i)const{return i==0?x:i==1?y:z;}
    V operator+(V v)const{return {x+v.x,y+v.y,z+v.z};}
    V operator-(V v)const{return {x-v.x,y-v.y,z-v.z};}
    V operator*(V v)const{return {x*v.x,y*v.y,z*v.z};}
    V operator*(float t)const{return {x*t,y*t,z*t};}
    V inv()const{return {1/x,1/y,1/z};}
    float dot(V v)const{return x*v.x+y*v.y+z*v.z;}
    V cross(V v)const{return {y*v.z-z*v.y,z*v.x-x*v.z,x*v.y-y*v.x};}
    float len()const{return sqrtf(dot(*this));}
    V norm()const{return *this*(1/max(1e-10f,len()));}
    V lo(V v)const{return {min(v.x,x),min(v.y,y),min(v.z,z)};}
    V hi(V v)const{return {max(v.x,x),max(v.y,y),max(v.z,z)};}
};
const V white{1,1,1}, sky{.22f,.78f,1.12f}, sun{1,.60f,.23f};
float sat(float x){return max(0.f,min(1.f,x));}
float sq(float x){return x*x;}
thread_local unsigned seed;
float randf(){seed ^= seed<<13;seed ^= seed>>17;seed ^= seed<<5;return float(seed>>8)*(1.f/16777216.f);}
V sphere(){float a=randf()*2*pi,b=randf()*2-1,d=sqrtf(max(0.f,1-b*b));return {cosf(a)*d,sinf(a)*d,b};}
struct Vert {V p,n;float u,v;};
struct Face {V p,a,b,n,center;Vert A,B,C;int map;};
struct Tex {
    int w,h;
    vector<unsigned char> pixels;
    V sample(float u,float v,float& alpha)const{
        float x=(u-floorf(u))*w-.5f, y=(1-(v-floorf(v)))*h-.5f;
        int i0=int(floorf(x)),j0=int(floorf(y)),i=(i0+w)%w,j=(j0+h)%h;
        x-=i0;y-=j0;
        int m[4]={j*w+i,j*w+(i+1)%w,((j+1)%h)*w+i,((j+1)%h)*w+(i+1)%w};
        float k[4]={(1-x)*(1-y),x*(1-y),(1-x)*y,x*y};
        V c{};alpha=0;
        for(int t=0;t<4;t++){
            auto p=pixels.data()+m[t]*4;
            c=c+V{float(p[0]),float(p[1]),float(p[2])}*k[t];
            alpha+=p[3]*k[t];
        }
        alpha/=255.f;c=c*(1/255.f);
        return c*c;
    }
};
vector<Tex> maps;
struct Box {
    V low{1e5,1e5,1e5},high{-1e5,-1e5,-1e5};
    void put(V p){low=low.lo(p);high=high.hi(p);}
    bool hit(V o,V id,float limit)const{
        V a=(low-o)*id,b=(high-o)*id,s=a.lo(b),e=a.hi(b);
        return max(max(s.x,s.y),max(s.z,.0001f))<=min(min(e.x,e.y),min(e.z,limit));
    }
};
struct Node{Box box;int start,count,l,r;};
vector<Face> faces;
vector<Node> nodes;
int build(int start,int count){
    int i=int(nodes.size()); nodes.push_back({});
    Node n{}; Box cent;
    for(int j=start;j<start+count;j++){auto f=faces[j];n.box.put(f.p);n.box.put(f.p+f.a);n.box.put(f.p+f.b);cent.put(f.center);}
    if(count<=5){n.start=start;n.count=count;}
    else{
        V d=cent.high-cent.low;int ax=d.x>d.y?(d.x>d.z?0:2):(d.y>d.z?1:2);
        int m=count/2;
        std::nth_element(faces.begin()+start,faces.begin()+start+m,faces.begin()+start+count,[ax](const Face&a,const Face&b){return a.center[ax]<b.center[ax];});
        n.l=build(start,m);n.r=build(start+m,count-m);
    }
    nodes[i]=n;return i;
}
struct Hit { int idx=-1; float t=50;V weights,albedo; };
template<bool shadow=false> bool cast(V o,V d,Hit& hit){
    V id=d.inv();int stack[64]={0},size=1;
    while(size) {
        const auto& n=nodes[stack[--size]];if(!n.box.hit(o,id,hit.t))continue;
        if(n.count==0){stack[size++]=n.r;stack[size++]=n.l;continue;}
        for(int i=n.start;i<n.start+n.count;i++){
            const auto& f=faces[i];V h=d.cross(f.b);float denom=f.a.dot(h);if(fabsf(denom)<1e-11f)continue;
            float k=1/denom;V s=o-f.p;float u=s.dot(h)*k;if(u<0||u>1)continue;
            V q=s.cross(f.a);float v=d.dot(q)*k;if(v<0||u+v>1)continue;
            float t=f.b.dot(q)*k;if(t<.000056f||t>=hit.t)continue;
            float a=1-u-v,alpha=1;
            V col=maps[f.map].sample(f.A.u*a+f.B.u*u+f.C.u*v,f.A.v*a+f.B.v*u+f.C.v*v,alpha);
            if(alpha<.48f)continue;
            hit={i,t,{a,u,v},col}; if(shadow)return true;
        }
    }
    return hit.idx>=0;
}
int width,height,samples;
V eye,right,up,center,key,edge,warm;
float span;
bool shade(float x,float y,V& result){
    V origin=center+eye*12+right*x+up*y;
    Hit hit;
    if(!cast(origin,eye*(-1),hit))return false;
    auto& f=faces[hit.idx]; auto w=hit.weights;
    V n=(f.A.n*w.x+f.B.n*w.y+f.C.n*w.z).norm();
    if(n.len()<.3f)n=f.n;
    V geom=f.n.dot(eye)>0?f.n:f.n*(-1);
    if(n.dot(geom)<0)n=n*(-1);
    V p=origin-eye*hit.t+geom*.0004f;
    float ao=1;
    V dir=(n+sphere()).norm();
    Hit oc;oc.t=.35f;
    if(cast(p,dir,oc))ao=.07f+.93f*sat(oc.t/.35f);
    if(dir.y<0 && p.y<.26f)ao*=.30f+.70f*sat(-p.y/(dir.y*.26f));
    auto col=hit.albedo;
    result=col*(V{.34f,.41f,.62f}+V{.12f,.13f,.14f}*n.y)*(.17f+.83f*ao);
    V k=(key+sphere()*.28f).norm();
    bool gold=col.x>col.z*1.5f&&col.x>.33f&&col.y>.11f;
    Hit shadow;
    if(k.dot(n)>0&&cast<true>(p,k,shadow)==false){
        float shine=powf(sat((k+eye).norm().dot(n)),gold?47.f:33.f);
        result=result+(col*(k.dot(n)*.94f)+white*((gold?.13f:.055f)*shine))*V{1.07f,1.01f,.93f};
    }
    k=(edge+sphere()*.16f).norm();shadow={};
    if(k.dot(n)>0 && !cast<true>(p,k,shadow)){
        float shine=powf(sat((k+eye).norm().dot(n)),20.f);
        result=result+(col*1.49f+white*(.19f+1.12f*shine))*V{.18f,1.14f,1.35f}*k.dot(n);
    }
    k=(warm+sphere()*.2f).norm();shadow={};
    if(k.dot(n)>0 && !cast<true>(p,k,shadow)){
        float shine=powf(sat((k+eye).norm().dot(n)),18.f);
        result=result+(col*1.44f+white*(.17f+1.65f*shine))*V{1.40f,.79f,.30f}*k.dot(n);
    }
    float rim=powf(sat(1-n.dot(eye)),4);
    result=result+V{.3f,.83f,1.f}*((.046f+.097f*sat(n.y))*rim*ao);
    return true;
}
template<class T> T get(){T t{};if(fread(&t,sizeof t,1,stdin)!=1)exit(2);return t;}
template<class T> void readVec(vector<T>& a,int n){if(n<=0||n>150000000)exit(3);a.resize(n);if(fread(a.data(),sizeof(T),n,stdin)!=size_t(n))exit(4);}
int main(int argc,char**argv){
#ifdef _WIN32
    _setmode(_fileno(stdin),_O_BINARY);_setmode(_fileno(stdout),_O_BINARY);
#endif
    if(argc!=10)return 1;
    width=atoi(argv[1]);height=atoi(argv[2]);samples=atoi(argv[3]);
    float az=atof(argv[4])*pi/180,el=atof(argv[5])*pi/180;
    span=atof(argv[6]);
    eye={sinf(az)*cosf(el),sinf(el),cosf(az)*cosf(el)};right={cosf(az),0,-sinf(az)};up=eye.cross(right);
    center={float(atof(argv[7])),float(atof(argv[8])),float(atof(argv[9]))};
    key=(eye*1.2f+up*1.27f-right*.61f).norm();
    edge=(eye*(-1.3f)+up*.54f+right*1.18f).norm();
    warm=(eye*(-1.25f)+up*.87f-right*1.15f).norm();
    int pieces=get<int>();
    for(int i=0;i<pieces;i++){
        Tex tex{};tex.w=get<int>();tex.h=get<int>();readVec(tex.pixels,4*tex.w*tex.h);
        maps.push_back(std::move(tex));
        vector<Vert> vert;vector<int> indices;
        readVec(vert,get<int>());readVec(indices,get<int>());
        for(size_t j=0;j+2<indices.size();j+=3){
            Vert A=vert.at(indices[j]),B=vert.at(indices[j+1]),C=vert.at(indices[j+2]);
            V a=B.p-A.p,b=C.p-A.p,n=a.cross(b);if(n.len()<1e-10f)continue;
            faces.push_back({A.p,a,b,n.norm(),(A.p+B.p+C.p)*(1.f/3),A,B,C,i});
        }
    }
    if(faces.empty())return 2;build(0,int(faces.size()));
    vector<unsigned char> rgba(width*height*4);std::atomic<int> next{0};
    auto draw=[&](){
        while(true){
            int y=next++;if(y>=height)return;
            for(int x=0;x<width;x++){
                seed=(x+y*width+1)*2654435761u;V c{};
                int count=0;
                for(int k=0;k<samples;k++){
                    V sample{};
                    if(shade((x+randf()-width*.5f)*span/height,(height*.5f-y-randf())*span/height,sample)){
                        c=c+sample;count++;
                    }
                }
                int j=(x+y*width)*4;
                if(count>0){
                    c=c*(1.f/count);
                    for(float v:{c.x,c.y,c.z}){
                        if(v>.68f)v=.68f+.32f*(1-expf((.68f-v)*3.125f));
                        rgba[j++]=int(sat(sqrtf(max(0.f,v)))*255.f+.5f);
                    }
                    rgba[j]=int(255.f*count/samples+.5f);
                }
            }
        }
    };
    vector<std::thread> threads;
    for(unsigned i=1;i<min(14u,std::thread::hardware_concurrency());i++)threads.emplace_back(draw);
    draw();for(auto&t:threads)t.join();
    fwrite(rgba.data(),1,rgba.size(),stdout);
}
