"""original.mp4 (Pexels 30179035, Joao Pavese) -> estabiliza, fecha o loop e repete lado a lado nos 3 monitores."""
import subprocess as sp, os, sys
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)),"congresso"))
def f(*a): sp.run(["ffmpeg","-hide_banner","-v","error","-y","-threads","2","-filter_threads","2",*a],check=True,creationflags=0x40)
f("-i","original.mp4","-vf","vidstabdetect=shakiness=4:tripod=1:result=t.trf","-f","null","-")
f("-i","original.mp4","-an","-vf","vidstabtransform=input=t.trf:tripod=1:optzoom=0:zoom=7:interpol=bicubic,crop=iw*0.985:ih*0.985,scale=1920:1080:flags=lanczos,setsar=1","-c:v","libx264","-preset","veryfast","-crf","14","est.mp4")
d=float(sp.check_output(["ffprobe","-v","error","-show_entries","format=duration","-of","csv=p=0","est.mp4"])); x=1.5
f("-i","est.mp4","-filter_complex",f"[0]split[a][b];[a]trim={x},setpts=PTS-STARTPTS[p];[b]trim=0:{x},setpts=PTS-STARTPTS[q];[p][q]xfade=fade:duration={x}:offset={d-2*x:.3f},split=4[l][m][r][u];[l][m][r]hstack=3,format=nv12[t];[u]select='eq(n\\,0)'[j]","-map","[t]","-r","24","-c:v","vp9_qsv","-b:v","9M","-maxrate","14M","-g","48","congresso3.webm","-map","[j]","-frames:v","1","-update","1","-q:v","2","congresso.jpg")
f("-i","est.mp4","-vf","fps=1/2.5,scale=640:-1,tile=3x2","-frames:v","1","quadros2.png")
print("ok",os.path.getsize("congresso3.webm"))
