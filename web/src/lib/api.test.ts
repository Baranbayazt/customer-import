import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError, api, downloadFile, filenameFromDisposition, toApiError, uploadFile } from './api';
import { session } from './auth';

function problem(status: number, body: object) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/problem+json' },
  });
}

describe('toApiError', () => {
  it('reads code, detail and extension fields from problem+json', async () => {
    const error = await toApiError(
      problem(400, {
        status: 400,
        title: 'Başlık satırı geçersiz',
        detail: 'Zorunlu sütunlar eksik: National ID, Birth Date',
        code: 'HEADER_INVALID',
        missingColumns: ['National ID', 'Birth Date'],
      }),
    );

    expect(error).toBeInstanceOf(ApiError);
    expect(error.status).toBe(400);
    expect(error.code).toBe('HEADER_INVALID');
    expect(error.detail).toBe('Zorunlu sütunlar eksik: National ID, Birth Date');
    expect(error.missingColumns).toEqual(['National ID', 'Birth Date']);
  });

  it('falls back to the status when the body is not problem+json', async () => {
    const error = await toApiError(new Response('<html>Bad gateway</html>', { status: 502 }));

    expect(error.status).toBe(502);
    expect(error.code).toBeUndefined();
    expect(error.missingColumns).toEqual([]);
  });
});

describe('api', () => {
  const fetchMock = vi.fn<typeof fetch>();

  beforeEach(() => {
    vi.stubGlobal('fetch', fetchMock);
    fetchMock.mockReset();
  });
  afterEach(() => vi.unstubAllGlobals());

  it('sends the bearer token and parses JSON', async () => {
    session.start({ token: 'jwt-1', username: 'operator' });
    fetchMock.mockResolvedValue(Response.json({ ok: true }));

    await expect(api('/imports')).resolves.toEqual({ ok: true });

    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toBe('/api/v1/imports');
    expect(new Headers(init?.headers).get('Authorization')).toBe('Bearer jwt-1');
  });

  it('ends the session as expired on 401', async () => {
    session.start({ token: 'jwt-1', username: 'operator' });
    fetchMock.mockResolvedValue(problem(401, { status: 401 }));

    await expect(api('/imports')).rejects.toMatchObject({ status: 401 });
    expect(session.get()).toBeNull();
    expect(session.isExpired()).toBe(true);
  });

  it('turns a network failure into a status 0 ApiError', async () => {
    fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));

    await expect(api('/imports')).rejects.toMatchObject({ status: 0 });
  });
});

describe('filenameFromDisposition', () => {
  it('prefers the RFC 5987 filename*', () => {
    expect(
      filenameFromDisposition(
        `attachment; filename="a.csv"; filename*=UTF-8''IMP-1-hatalar%C3%A7.csv`,
        'x.csv',
      ),
    ).toBe('IMP-1-hatalarç.csv');
  });

  it('reads a quoted filename', () => {
    expect(
      filenameFromDisposition('attachment; filename="IMP-20261128-000042-hatalar.csv"', 'x.csv'),
    ).toBe('IMP-20261128-000042-hatalar.csv');
  });

  it('reads an unquoted filename, as the API sends it', () => {
    expect(filenameFromDisposition('attachment; filename=IMP-20261129-000001-hatalar.csv', 'x.csv')).toBe(
      'IMP-20261129-000001-hatalar.csv',
    );
  });

  it('uses the fallback when the header is missing', () => {
    expect(filenameFromDisposition(null, 'x.csv')).toBe('x.csv');
  });
});

describe('downloadFile', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
    vi.useRealTimers();
  });

  it('keeps the blob url alive until the browser has started the download', async () => {
    vi.useFakeTimers();
    vi.stubGlobal('fetch', vi.fn<typeof fetch>().mockResolvedValue(new Response('a,b\r\n')));
    const revoke = vi.fn();
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: () => 'blob:x', revokeObjectURL: revoke }));
    let attached = false;
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      attached = document.body.contains(this);
    });

    await downloadFile('/imports/1/errors/export', 'hatalar.csv');

    expect(attached).toBe(true);
    expect(revoke).not.toHaveBeenCalled();
    await vi.runAllTimersAsync();
    expect(revoke).toHaveBeenCalledWith('blob:x');
    expect(document.querySelector('a[download]')).toBeNull();
  });

describe('uploadFile', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('rejects instead of hanging when a success response has no JSON body', async () => {
    class EmptyBodyXhr {
      status = 202;
      responseText = '';
      upload = {};
      onload: (() => void) | null = null;
      open() {}
      setRequestHeader() {}
      getResponseHeader() {
        return null;
      }
      abort() {}
      send() {
        queueMicrotask(() => this.onload?.());
      }
    }
    vi.stubGlobal('XMLHttpRequest', EmptyBodyXhr);

    const result = uploadFile('/imports', new File(['x'], 'a.csv'), { onProgress: () => {}, signal: new AbortController().signal });

    await expect(result).rejects.toBeInstanceOf(ApiError);
  });
});
});

describe('uploadFile outcomes', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    session.end();
  });

  function xhrWith(status: number, body: string) {
    return class {
      status = status;
      responseText = body;
      upload = {};
      onload: (() => void) | null = null;
      onabort: (() => void) | null = null;
      open() {}
      setRequestHeader() {}
      getResponseHeader() {
        return 'application/problem+json';
      }
      abort() {
        queueMicrotask(() => this.onabort?.());
      }
      send() {}
      fire() {
        this.onload?.();
      }
    };
  }

  it('ends the session when the upload is answered with 401', async () => {
    session.start({ token: 't', username: 'user1' });
    const Xhr = xhrWith(401, '{"status":401}');
    let instance: InstanceType<typeof Xhr> | undefined;
    vi.stubGlobal('XMLHttpRequest', class extends Xhr {
      constructor() {
        super();
        instance = this; // eslint-disable-line @typescript-eslint/no-this-alias
      }
    });

    const result = uploadFile('/imports', new File(['x'], 'a.csv'), { onProgress: () => {}, signal: new AbortController().signal });
    instance!.fire();

    await expect(result).rejects.toMatchObject({ status: 401 });
    expect(session.get()).toBeNull();
  });

  it('rejects with an AbortError when cancelled', async () => {
    vi.stubGlobal('XMLHttpRequest', xhrWith(202, '{}'));
    const controller = new AbortController();

    const result = uploadFile('/imports', new File(['x'], 'a.csv'), { onProgress: () => {}, signal: controller.signal });
    controller.abort();

    await expect(result).rejects.toMatchObject({ name: 'AbortError' });
  });
});
