"""Run an isolated inference workload against locally downloaded Qwen weights."""
import json
from pathlib import Path
from time import monotonic
import torch
from transformers import AutoModelForCausalLM, AutoTokenizer

root = Path(__file__).resolve().parents[1] / '.work'
model_dir = root / 'qwen'
tokenizer = AutoTokenizer.from_pretrained(model_dir, local_files_only=True)
model = AutoModelForCausalLM.from_pretrained(model_dir, torch_dtype=torch.float16,
    use_safetensors=True, local_files_only=True).eval().to('cuda')
prompt = tokenizer.apply_chat_template(
    [{'role': 'user', 'content':'你在第七避难所生活。写下今日的食物、工作和交易安排。'}],
    tokenize=False, add_generation_prompt=True)
data = tokenizer(prompt, return_tensors='pt').to('cuda')
with torch.inference_mode():
    start = monotonic()
    n = 0
    while monotonic() - start < 150 and not (root / 'stop').exists():
        out = model.generate(**data, do_sample=False, min_new_tokens=64, max_new_tokens=64,
                             pad_token_id=tokenizer.eos_token_id)
        torch.cuda.synchronize()
        n += 1
        status = dict(requests=n, tokens=n*64, seconds=round(monotonic()-start,3),
                      device=torch.cuda.get_device_name(), model=model.config.model_type)
        (root / 'progress.tmp').write_text(json.dumps(status))
        (root / 'progress.json').unlink(missing_ok=True)
        (root / 'progress.tmp').rename(root / 'progress.json')
        if '--check' in __import__('sys').argv:
            print(status)
            break
