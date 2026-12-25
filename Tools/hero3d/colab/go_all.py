# Unpacks the newest scripts and starts run_all.sh with the list in jobs.txt.
import subprocess
subprocess.run(['tar', 'xzf', '/content/more.tgz', '-C', '/content/job'], check=True); jobs = open('/content/job/jobs.txt').read().split()
subprocess.Popen(['bash', '-c', 'cd /content/job; nohup bash run_all.sh ' + ' '.join(jobs) + ' > run_all.log 2>&1'], start_new_session=True); print('queued', len(jobs) - 1, 'models')
