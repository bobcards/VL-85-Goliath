# The Goliath's rotor sound: a slow, deep blade slap, six blades a turn, with the air rushing behind it. One turn-locked loop outside, a muffled one inside.
import numpy as np, sys, wave
R=44100; BLADES=6; PASS=134*1.02/60*BLADES; TURNS=9; N=int(round(R*TURNS*BLADES/PASS)); rng=np.random.default_rng(85)
t=np.arange(N)/R; gap=N/(TURNS*BLADES)
def band(lo,hi,roll=.25):            # noise that repeats exactly once per loop, so there is no seam
    f=np.fft.rfftfreq(N,1/R); g=1/(1+np.exp(-(np.log2(np.maximum(f,1)/lo))/roll))*1/(1+np.exp((np.log2(np.maximum(f,1)/hi))/roll))
    x=np.fft.irfft(g*np.exp(2j*np.pi*rng.random(len(f))),N); return x/np.std(x)
def filt(x,lo,hi,roll=.25):
    f=np.fft.rfftfreq(N,1/R); g=1/(1+np.exp(-(np.log2(np.maximum(f,1)/lo))/roll))*1/(1+np.exp((np.log2(np.maximum(f,1)/hi))/roll)); return np.fft.irfft(np.fft.rfft(x)*g,N)
def at(k): return ((np.arange(N)-k*gap+N/2)%N-N/2)/R      # seconds from slap k, wrapping round the loop
BL=[(1.0,1.0),(.88,1.03),(.95,.98),(.85,1.04),(.93,1.01),(.87,.97)]            # each blade is slightly different
thump=np.zeros(N); crack=np.zeros(N); swish=np.zeros(N); n1=band(260,1100); n2=band(500,3200)
for k in range(TURNS*BLADES):
    a,p=BL[k%BLADES]; s=at(k); a*=1+.06*rng.standard_normal(); on=s>=0; e=np.where(on,1-np.exp(-s.clip(0)/.0035),0)
    ph=2*np.pi*p*(46*s+ (64/18)*(1-np.exp(-18*s.clip(0))))            # drops from about 110 to 46 Hz
    thump+=a*e*np.exp(-s.clip(0)/.029)*np.sin(ph)*on+.45*a*e*np.exp(-s.clip(0)/.017)*np.sin(2.02*ph+.6)*on
    crack+=a*e*np.exp(-s.clip(0)/.009)*n1*on
    swish+=a*np.exp(-((s+.009)/.020)**2)*n2
sub=np.sin(2*np.pi*round(N/R*PASS*2)/N*np.arange(N))*.10
outside=np.tanh(1.5*(1.0*thump+.55*crack+.18*swish+sub+.035*band(90,700)))
inside=filt(np.tanh(1.3*(1.0*thump+.10*crack+.03*swish+1.4*sub)),25,330)+.03*band(60,260)
for n,x in(('rotor_out',outside),('rotor_in',inside)):
    x=x-x.mean(); x*=.92/np.abs(x).max(); y=(x*32767).astype('<i2')
    y.tofile(f'{sys.argv[1]}/{n}.pcm')
    seam=abs(int(y[0])-int(y[-1])); step=np.abs(np.diff(y.astype(int))).max(); f=np.abs(np.fft.rfft(x))**2; hz=np.fft.rfftfreq(N,1/R)
    print(n,f'{N/R:.2f} s, {PASS:.2f} slaps/s, seam jump {seam} vs biggest normal step {step}, loudness {np.sqrt((x**2).mean()):.2f}, energy <150Hz {f[hz<150].sum()/f.sum():.0%}, 150-1000 {f[(hz>=150)&(hz<1000)].sum()/f.sum():.0%}, above {f[hz>=1000].sum()/f.sum():.0%}')
# What you hear with both rotors turning, for a preview
o=np.fromfile(f'{sys.argv[1]}/rotor_out.pcm','<i2')/32768; i=np.fromfile(f'{sys.argv[1]}/rotor_in.pcm','<i2')/32768
two=lambda x:(x+.8*np.roll(x,int(gap/2))); mix=np.concatenate([np.tile(two(o),2),np.tile(two(i),2)]); mix*=.9/np.abs(mix).max()
w=wave.open(sys.argv[2],'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((mix*32767).astype('<i2').tobytes()); w.close()
