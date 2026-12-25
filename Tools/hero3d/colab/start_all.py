# Unpacks the job and starts only the setup and the downloads. run_all.sh waits for both.
import subprocess, os
p = [x for x in ('/content/job.tgz', '/job.tgz', '/root/job.tgz') if os.path.exists(x)][0]
subprocess.run(['tar', 'xzf', p, '-C', '/content'], check=True); subprocess.run('chmod +x /content/job/*.sh; rm -f /content/job/state*', shell=True)
subprocess.Popen('cd /content/job; nohup bash fetch.sh > fetch.log 2>&1 &', shell=True, start_new_session=True)
subprocess.Popen('cd /content/job; nohup bash -c "bash setup.sh > setup.log 2>&1 && echo SETUP-OK > state_setup || echo SETUP-FAILED > state_setup" > /dev/null 2>&1 &', shell=True, start_new_session=True); print('started')
