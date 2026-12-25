import subprocess, os, glob
p = [x for x in ('/content/job.tgz', '/job.tgz', '/root/job.tgz') if os.path.exists(x)][0]
subprocess.run(['tar', 'xzf', p, '-C', '/content'], check=True); subprocess.run('chmod +x /content/job/*.sh; rm -f /content/job/state', shell=True)
subprocess.Popen('cd /content/job; nohup bash fetch.sh > fetch.log 2>&1 &', shell=True, start_new_session=True); subprocess.Popen('cd /content/job; nohup bash run.sh 7 > run.log 2>&1 &', shell=True, start_new_session=True); print('started')
