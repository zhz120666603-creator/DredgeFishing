"""Original non-musical chest Foley, deterministic per material. 44.1kHz mono PCM."""
from pathlib import Path
import numpy as np,wave
rate=44100
out=Path(__file__).resolve().parent/'DredgeFishing/EmbeddedAssets/Audio'
def band(noise,low,high):
    f=np.fft.rfftfreq(len(noise),1/rate)
    g=(1-np.exp(-(f/max(1.,low))**2))*np.exp(-(f/high)**4)
    return np.fft.irfft(np.fft.rfft(noise)*g,len(noise))
def soft(t,c,width):return np.exp(-((t-c)/width)**2)
def pulse(t,at,modes):
    u=np.maximum(t-at,0); attack=np.minimum(u/.008,1)
    return (t>=at)*attack*sum(g*np.sin(2*np.pi*f*u)*np.exp(-u/tau) for f,g,tau in modes)
def write(name,x):
    x=x-x.mean()
    x*=np.minimum(1,np.arange(len(x))/220)*np.minimum(1,np.arange(len(x))[::-1]/2200)
    x=np.tanh(x)
    x*=.58/max(1e-9,np.max(np.abs(x)))
    with wave.open(str(out/(name+'.wav')),'wb') as w:
        w.setparams((1,2,rate,0,'NONE','NONE'));w.writeframes((32767*x).astype('<i2').tobytes())
    print(name,'peak',round(np.max(abs(x)),3),'rms',round(np.sqrt(np.mean(x*x)),3))
materials={
 'wood':(1.02,[(85,.8,.04),(147,.43,.055),(250,.19,.035)],[(130,.4,.05),(238,.23,.03)],410,.48),
 'stone':(1.14,[(57,.81,.09),(104,.42,.07),(192,.19,.054)],[(76,.65,.07),(166,.31,.035)],300,.58),
 'silver':(.97,[(104,.68,.04),(225,.28,.07),(573,.13,.065),(891,.08,.045)],[(134,.38,.07),(390,.25,.045),(719,.12,.09)],670,.36),
 'gold':(1.08,[(75,.72,.055),(178,.35,.085),(433,.19,.06),(768,.08,.09)],[(95,.6,.07),(277,.32,.065),(631,.11,.075)],520,.43),
 'aberrant':(1.16,[(52,.83,.09),(99,.42,.075),(217,.19,.05)],[(69,.64,.09),(155,.24,.06)],380,.50),
}
for i,(kind,(duration,click_modes,settle_modes,high,friction)) in enumerate(materials.items()):
    rng=np.random.default_rng(347530+i)
    t=np.arange(int(rate*duration))/rate;n=rng.normal(size=t.shape)
    # A single quiet latch release, then tapered irregular friction (not a buzzy periodic train).
    latch=pulse(t,.025,click_modes)+.18*pulse(t,.084,click_modes)
    latch+=.14*band(n,220,1800)*soft(t,.038,.013)
    env=soft(t,.26,.08)*.55+soft(t,.46,.13)*.76+soft(t,.68,.11)*.39
    flow=band(n,65,high)*env*friction*2.1
    micro=band(rng.normal(size=t.shape),100,high*1.8)*env*.13
    heavy=pulse(t,duration-.185,settle_modes)*.67
    body=band(rng.normal(size=t.shape),42,190)*soft(t,duration-.16,.065)*.4
    wet=0
    if kind=='aberrant':
        n2=band(rng.normal(size=t.shape),82,240)
        wet=n2*(soft(t,.39,.07)+.4*soft(t,.61,.11))*.38
    write('chest_open_'+kind,latch+flow+micro+heavy+body+wet)
(out/'chest_creak.wav').write_bytes((out/'chest_open_wood.wav').read_bytes())
