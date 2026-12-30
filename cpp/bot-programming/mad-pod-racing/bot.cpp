// Mad Pod Racing, Gold. Rolling-horizon search over steering and throttle.
#include <algorithm>
#include <array>
#include <chrono>
#include <cmath>
#include <iostream>
using namespace std;
using Clock = chrono::steady_clock;
constexpr double DEG = 3.141592653589793 / 180;
constexpr int H=14;
struct Vec {
    double x=0,y=0;
    Vec operator+(Vec b)const{return {x+b.x,y+b.y};}
    Vec operator-(Vec b)const{return {x-b.x,y-b.y};}
    Vec operator*(double k)const{return {x*k,y*k};}
    double dot(Vec b)const{return x*b.x+y*b.y;}
    double sq()const{return dot(*this);}
    double len()const{return sqrt(sq());}
    Vec unit()const{return *this*(1/max(1e-8,len()));}
    double angle()const{return atan2(y,x)/DEG;}
};
double delta(double a) {while(a>180)a-=360;while(a< -180)a+=360;return a;}
Vec dir(double a){return {cos(a*DEG),sin(a*DEG)};}
int n,laps,finishLine,turn;
Vec cp[8];
double track[9],longest;
bool canBoost=true;
unsigned state=912435;
unsigned rnd(){state^=state<<13;state^=state>>17;state^=state<<5;return state;}
struct Move {double rot=0; int power=100;}; // -1 shield, 650 boost
struct Pod {
    Vec p,v;
    double angle=0;
    int next=1, passed=0,shield=0;
    Vec target() const { return cp[next]-p; }
    void apply(Move a) {
        angle=delta(angle+a.rot);
        if(a.power<0)shield=3;
        if(!shield)v=v+dir(angle)*a.power;
    }
    void advance(double dt) {
        Vec d=target();
        double t=clamp(d.dot(v)/max(1.0,v.sq()),0.,dt);
        if((d-v*t).sq()<598*598){ next=(next+1)%n; ++passed; }
        p=p+v*dt;
    }
    void friction(){
        p={floor(p.x+.5),floor(p.y+.5)};
        v={trunc(v.x*.85),trunc(v.y*.85)};
        if(shield) --shield;
    }
    // Continuous distance along the course, plus a bonus for each validated gate.
    double progress() const {
        int goal=passed+1;
        return (goal/n)*track[n]+track[goal%n]-target().len()+passed*1350.;
    }
    double estimate() const {
        Vec aim=target(), u=aim.unit();
        double forward=v.dot(u);
        double lateral=abs(v.x*u.y-v.y*u.x);
        return progress()+2.1*forward-.85*lateral+260*dir(angle).dot(u);
    }
};
using Plan=array<Move,H>;
Move steer(const Pod &p, Vec d, bool start=false) {
    double a=delta(d.angle()-p.angle);
    return {start?a:clamp(a,-18.,18.),abs(a)>98 && !start?0:100};
}
Move drive(Pod p, bool start=false){
    Vec d=p.target();
    double t=clamp(d.dot(p.v)/max(1.,p.v.sq()),0.,3.0);
    if(t>0 && (d-p.v*t).sq()<480*480 && p.passed+1<finishLine)
        d=cp[(p.next+1)%n]-p.p;
    return steer(p,d-p.v*min(3.,d.len()/max(1.,p.v.len())*.8),start);
}
void mutate(Plan &a,int horizon,bool shields){
    int i=rnd()%horizon;
    Move &m=a[i];
    if(shields && i<3 && rnd()%10==0) {m.power=-1;return;}
    if(m.power!=650 && rnd()%4==0) m.power=rnd()%2?100:(rnd()%2?0:int(rnd()%101));
    else {
        const double bound=(turn==0 && !i)?180:18;
        if(rnd()%3==0)m.rot=rnd()%2?18:-18;
        else m.rot=clamp(m.rot+(int(rnd()%2001)-1000)*.014,-bound,bound);
    }
}
Clock::time_point deadline;
bool plenty(){return Clock::now()<deadline;}
double soloScore(Pod a,const Plan &moves){
    double early=0;
    for(int t=0;t<H;t++){
        a.apply(moves[t]); a.advance(1); a.friction();
        if(a.passed>=finishLine)return 1e6-10000*t;
        early+=a.passed*48;
        if(t==5 || t==9)early+=a.progress()*.18;
    }
    return early+a.estimate();
}
Plan planRoute(Pod pod,Plan prev,int budget,bool boost){
    // Keep a shifted plan from the previous turn and an independent steering plan.
    Plan seed{};
    Pod p=pod;
    for(int i=0;i<H;i++){
        seed[i]=drive(p,!turn&&!i);
        if(!i && boost) seed[i].power=650;
        p.apply(seed[i]); p.advance(1); p.friction();
    }
    if(!turn)prev=seed;
    else {
        for(int i=0;i<H-1;i++)prev[i]=prev[i+1];
        prev[H-1]=seed[H-1];
        if(boost)prev[0]=seed[0];
    }
    array<Plan,4> pool={prev,seed,prev,seed};
    double scores[4];
    for(int i=0;i<4;i++)scores[i]=soloScore(pod,pool[i]);
    for(int i=0;i<budget;i++){
        if(!(i%32)&&!plenty())break;
        int j=i%4;
        Plan cand=pool[j];
        if(rnd()%8==0){
            int k=rnd()%4;
            for(int t=rnd()%H;t<H;t++)cand[t]=pool[k][t];
        }
        for(int m=1+rnd()%4;m;m--)mutate(cand,H,false);
        double sc=soloScore(pod,cand);
        if(sc>=scores[j]){scores[j]=sc;pool[j]=cand;}
    }
    return pool[max_element(scores,scores+4)-scores];
}
using Fleet=array<Pod,4>;
using Orders=array<Plan,4>;
// Search for the first contact in the remaining fraction of the turn.
double contact(const Pod& a,const Pod& b,double dt){
    Vec d=b.p-a.p,v=a.v-b.v;
    double approach=d.dot(v);
    if(approach<=1e-7)return 2;
    double c=d.sq()-800*800;
    if(c<=0)return 0;
    if(c>2*approach*dt)return 2;
    double vv=v.sq(),disc=approach*approach-vv*c;
    if(disc<=0)return 2;
    return c/(approach+sqrt(disc));
}
void bounce(Pod &a,Pod &b){
    Vec u=(b.p-a.p).unit();
    double ia=a.shield?.1:1,ib=b.shield?.1:1;
    double impulse=(a.v-b.v).dot(u)/(ia+ib);
    Vec f=u*(impulse+max(120.,impulse));
    a.v=a.v-f*ia;b.v=b.v+f*ib;
}
void step(Fleet &f){
    double left=1;
    for(int count=0;count<10 && left>1e-7;count++){
        int x=-1,y=-1;double dt=left;
        for(int i=0;i<4;i++)for(int j=0;j<i;j++){
            double t=contact(f[i],f[j],dt);
            if(t<=dt){dt=t;x=i;y=j;}
        }
        if(x<0)break;
        for(auto &a:f)a.advance(dt);
        left-=dt;
        bounce(f[x],f[y]);
    }
    for(auto &a:f){a.advance(left);a.friction();}
}
constexpr int DEPTH=10;
int lead,enemy;
bool block;
double teamScore(Fleet f,const Orders &moves){
    double score=0;
    const int helper=1-lead;
    for(int t=0;t<DEPTH;t++){
        for(int i=0;i<4;i++)f[i].apply(moves[i][t]);
        step(f);
        bool win=max(f[0].passed,f[1].passed)>=finishLine;
        bool loss=max(f[2].passed,f[3].passed)>=finishLine;
        if(win || loss)return (win&&!loss?1:-1)*(2e6-50000*t)+score;
        if(t==2 || t==5 || t==DEPTH-1){
            double a=f[lead].estimate(),b=f[helper].estimate();
            double e=f[enemy].estimate(),g=f[5-enemy].estimate();
            double ours=max(a,b)+.17*min(a,b);
            if(block){
                const auto &r=f[enemy];
                Vec station=cp[r.next];
                if(r.target().len()<1900)station=cp[(r.next+1)%n];
                Vec intercept=r.p+r.v*2+(station-r.p).unit()*600;
                double gap=(intercept-f[helper].p-f[helper].v*.8).len();
                ours=a-.32*gap;
            }
            double theirs=.67*max(e,g)+.19*min(e,g);
            score+=(ours-theirs)*(t==2?.20:(t==5?.32:1.));
        }
    }
    return score;
}
Orders choose(const Fleet &f,Orders prev){
    lead=f[1].progress()>f[0].progress()?1:0;
    enemy=f[3].progress()>f[2].progress()?3:2;
    int helper=1-lead;
    block=f[lead].progress()-f[helper].progress()>2900;
    int booster=-1;
    const Pod &a=f[lead];
    if(canBoost && !a.shield && (!turn || abs(delta((a.target()-a.v*2).angle()-a.angle))<6)
       && (a.target().len()>.78*longest || a.target().len()>6200 || (a.passed+1==finishLine && a.target().len()>1300)))
        booster=lead;
    Orders orders;
    for(int i=0;i<4;i++)
        orders[i]=planRoute(f[i],prev[i],i<2?1300:320,booster==i);
    if(block){
        Pod r=f[enemy],p=f[helper];
        Vec pred[H+1];pred[0]=r.p;
        for(int i=0;i<H;i++){
            r.apply(orders[enemy][i]); r.advance(1); r.friction();pred[i+1]=r.p;
        }
        for(int i=0;i<H;i++){
            int t=clamp(i+int((pred[i]-p.p).len()/550)+1,i+1,H);
            Move m=steer(p,pred[t]-p.p-p.v*2);
            orders[helper][i]=m;
            p.apply(m);p.advance(1);p.friction();
        }
    }
    double best=teamScore(f,orders);
    for(int i=0;i<2400;i++){
        if(!(i%16)&&!plenty())break;
        Orders trial=orders;
        int j=rnd()%2;
        for(int k=1+rnd()%3;k;k--)mutate(trial[j],DEPTH,true);
        if(i<2)trial[i][0].power=-1;
        double s=teamScore(f,trial);
        if(s>best+.01){best=s;orders=trial;}
    }
    return orders;
}
int main(){
    ios::sync_with_stdio(false);cin.tie(nullptr);
    if(!(cin>>laps>>n))return 0;
    finishLine=laps*n;
    for(int i=0;i<n;i++)cin>>cp[i].x>>cp[i].y;
    for(int i=0;i<n;i++){
        double l=(cp[(i+1)%n]-cp[i]).len();
        track[i+1]=track[i]+l;longest=max(l,longest);
    }
    Fleet f{};Orders prev{};
    for(turn=0;;turn++){
        for(auto &p:f){
            int id;
            if(!(cin>>p.p.x>>p.p.y>>p.v.x>>p.v.y>>p.angle>>id))return 0;
            if(turn && p.next!=id)++p.passed;
            p.next=id;
            if(!turn)p.angle=p.target().angle();
        }
        deadline=Clock::now()+chrono::milliseconds(42);
        prev=choose(f,prev);
        for(int i=0;i<2;i++){
            Move m=prev[i][0]; Pod &p=f[i];
            Vec aim=p.p+dir(p.angle+m.rot)*10000;
            cout<<lround(aim.x)<<' '<<lround(aim.y)<<' ';
            if(m.power<0){cout<<"SHIELD";p.shield=3;}
            else if(m.power==650 && canBoost){cout<<"BOOST";canBoost=false;}
            else cout<<min(100,m.power);
            if(p.shield)--p.shield;
            cout<<'\n';
        }
        cout<<flush;
    }
}
